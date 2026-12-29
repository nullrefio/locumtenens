#!/usr/bin/env python3
"""Builds the embedded market-data aggregates for the LocumTenens demo (market data plan, phase 0).

Reads the public source files on D:\\npi and D:\\geo (never writes there) and writes small aggregate CSVs
plus manifest.json into src/Nullref.LocumTenens.MockData/Resources/MarketData/. Files over 1 MB are gzipped.
Phase 4 adds the hospital-level cost-report table and the nursing-home-by-quarter staffing table (extra files of the
cms-cost-report and cms-pbj sources). Phase 2 adds county shortage areas and profiles, the reduced ZIP table (an embedded resource in
Nullref.LocumTenens.Infrastructure) and the county map geometry (static website assets under
Website/public/market/counties/).

    python build.py                    # build everything
    python build.py --only pbj bea     # build some pieces (manifest is rewritten from what exists)
    python build.py --npi D:/npi --geo D:/geo --out <dir>
    python build.py --only counties --boundaries D:/geo/boundaries/cb_2024_us_county_5m.zip

Needs Python 3 with pandas and openpyxl; the county geometry also needs pyshp and shapely (>= 2.1). The embedded files are the contract with the seeder's loader
(MockDataSeeder.MarketData.cs): column names and order here must match its expected headers.

Re-running is idempotent: the output is deterministic for the same inputs.
"""
import argparse
import csv
import gzip
import io
import json
import os
import sys
import zipfile

import pandas as pd

HERE = os.path.dirname(os.path.abspath(__file__))
DEFAULT_OUT = os.path.normpath(os.path.join(
    HERE, "..", "..", "src", "Nullref.LocumTenens.MockData", "Resources", "MarketData"))

STATES = {
    "Alabama": "AL", "Alaska": "AK", "Arizona": "AZ", "Arkansas": "AR", "California": "CA", "Colorado": "CO",
    "Connecticut": "CT", "Delaware": "DE", "District of Columbia": "DC", "Florida": "FL", "Georgia": "GA",
    "Hawaii": "HI", "Idaho": "ID", "Illinois": "IL", "Indiana": "IN", "Iowa": "IA", "Kansas": "KS",
    "Kentucky": "KY", "Louisiana": "LA", "Maine": "ME", "Maryland": "MD", "Massachusetts": "MA",
    "Michigan": "MI", "Minnesota": "MN", "Mississippi": "MS", "Missouri": "MO", "Montana": "MT",
    "Nebraska": "NE", "Nevada": "NV", "New Hampshire": "NH", "New Jersey": "NJ", "New Mexico": "NM",
    "New York": "NY", "North Carolina": "NC", "North Dakota": "ND", "Ohio": "OH", "Oklahoma": "OK",
    "Oregon": "OR", "Pennsylvania": "PA", "Rhode Island": "RI", "South Carolina": "SC", "South Dakota": "SD",
    "Tennessee": "TN", "Texas": "TX", "Utah": "UT", "Vermont": "VT", "Virginia": "VA", "Washington": "WA",
    "West Virginia": "WV", "Wisconsin": "WI", "Wyoming": "WY",
}
ABBRS = set(STATES.values())

# The professions /market offers (the minimal MarketProfessionMap subset, plan D8). Keep in step with
# MarketProfessionMap.cs: (HRSA "Profession" name, BLS OEWS SOC code). A coverage test in the
# Services.Core tests fails when the two drift. Podiatrists are left out on purpose: HRSA publishes their
# projection nationally only, so a state map of them would be blank.
PROFESSIONS = [
    ("Anesthesiology Physicians", "29-1211"),
    ("Cardiology Physicians", "29-1212"),
    ("Emergency Medicine Physicians", "29-1214"),
    ("Family Medicine Physicians", "29-1215"),
    ("General Internal Medicine Physicians", "29-1216"),
    ("Neurology Physicians", "29-1217"),
    ("Obstetrics & Gynecology Physicians", "29-1218"),
    ("Orthopedic Surgery Physicians", "29-1242"),
    ("Pediatrics Physicians", "29-1221"),
    ("Adult Psychiatry", "29-1223"),
    ("Radiology Physicians", "29-1224"),
    ("Nurse Practitioners", "29-1171"),
    ("Physician Assistants", "29-1071"),
    ("Nurse Anesthetists", "29-1151"),
    ("Nurse Midwives", "29-1161"),
    ("Psychologists", "19-3033"),
]

# Occupations whose state wage the pay pages and the seeder need but that have no HRSA projection profession of their own.
# Keep in step with Infrastructure/OccupationMap.cs (a Services.Core test fails when a mapped SOC has no wage rows).
# 29-0000 is all healthcare practitioners and technical occupations, the fallback ratio where a state's own median is
# not published. "Surgeons, All Other" is 29-1249 in the May 2025 file (the coordinator's brief said 29-1248, which the file does not have).
EXTRA_WAGE_SOCS = ["29-1229", "29-1249", "29-1241", "29-1141", "21-1022", "29-1181", "29-1021", "29-1081", "29-0000"]

POSTING_SECTORS = ["Nursing", "Physicians & Surgeons", "Therapy", "Dental", "Pharmacy",
                   "Medical Technician", "Personal Care & Home Health"]

SOURCES = {
    "hrsa-projections": dict(
        name="HRSA workforce projections 2023-2038", publisher="HRSA National Center for Health Workforce Analysis",
        url="https://data.hrsa.gov/DataDownload/StaticDocuments/Workforce_Projections_FullData.xlsx",
        licence="Public domain (US federal government work)", asOf="2025-12-18", file="workforce_projection.csv"),
    "bls-oews": dict(
        name="Occupational wages by state, May 2025", publisher="US Bureau of Labor Statistics (OEWS)",
        url="https://www.bls.gov/oes/tables.htm", licence="Public domain (US federal government work)",
        asOf="2025-05", file="occupation_wage.csv"),
    "bea-rpp": dict(
        name="Regional price parities by state", publisher="US Bureau of Economic Analysis",
        url="https://www.bea.gov/data/prices-inflation/regional-price-parities-state-and-metro-area",
        licence="Public domain (US federal government work)", asOf="2024", file="price_parity.csv"),
    "cms-cost-report": dict(
        name="Hospital contract labor, state totals", publisher="CMS Hospital Provider Cost Report",
        url="https://data.cms.gov/provider-compliance/cost-report/hospital-provider-cost-report",
        licence="Public domain (US federal government work)", asOf="fiscal years beginning Oct 2023 – Sep 2024 (CMS 2024 file)", file="hospital_contract_labor_state.csv"),
    "cms-pbj": dict(
        name="Nursing-home agency staffing, state totals", publisher="CMS Payroll-Based Journal (PBJ) daily nurse staffing",
        url="https://data.cms.gov/quality-of-care/payroll-based-journal-daily-nurse-staffing",
        licence="Public domain (US federal government work)", asOf="2026Q2", file="nursing_home_staffing_state.csv"),
    "indeed-postings": dict(
        name="Indeed job postings index by sector (US)", publisher="Indeed Hiring Lab",
        url="https://github.com/hiring-lab/job_postings_tracker", licence="CC BY 4.0, credit Indeed Hiring Lab",
        asOf="2026-11-06", file="postings_index.csv"),
    # ---- phase 2: counties
    "hrsa-hpsa": dict(
        name="Health professional shortage areas by county (primary care, dental, mental health)",
        publisher="HRSA Data Warehouse (HPSA Find)",
        url="https://data.hrsa.gov/data/download", licence="Public domain (US federal government work)",
        asOf="2026-10-03", file="shortage_area_county.csv"),
    "census-county": dict(
        name="County profile: population, rent and income", publisher="US Census Bureau (ACS 5-year 2020-2024, Population Estimates 2025)",
        url="https://www.census.gov/data/developers/data-sets/acs-5year.html", licence="Public domain (US federal government work)",
        asOf="2020-2024", file="county_profile.csv"),
    "geonames-zip": dict(
        name="Real ZIP codes with place, population and county", publisher="GeoNames postal codes, with the HUD USER ZIP-county crosswalk",
        url="https://download.geonames.org/export/zip/US.zip",
        licence="CC BY 4.0 (GeoNames, credit geonames.org); county from HUD-USPS ZIP Code Crosswalk (HUD USER)",
        asOf="2026-10", file="zip_place.csv.gz", dir="zip"),
    "census-boundaries": dict(
        name="County boundaries, 1:5,000,000 cartographic file 2024", publisher="US Census Bureau (TIGER/Line cartographic boundaries)",
        url="https://www2.census.gov/geo/tiger/GENZ2024/shp/cb_2024_us_county_5m.zip",
        licence="Public domain (US federal government work)", asOf="2024", file="counties/{STATE}.json", dir="web"),
}


def num(v, digits=None):
    """CSV text for a number; blank for a missing value (never a zero)."""
    if v is None or pd.isna(v):
        return ""
    if digits is not None:
        return f"{float(v):.{digits}f}"
    f = float(v)
    return str(int(f)) if f == int(f) else repr(f)


def write_csv(out, name, header, rows, force_gzip=False):
    """Writes rows (sorted by the caller) as LF CSV; gzips over 1 MB. Returns (file name, row count)."""
    buf = io.StringIO(newline="")
    w = csv.writer(buf, lineterminator="\n")
    w.writerow(header)
    n = 0
    for r in rows:
        w.writerow(r)
        n += 1
    data = buf.getvalue().encode("utf-8")
    os.makedirs(out, exist_ok=True)
    for stale in (name, name + ".gz"):
        p = os.path.join(out, stale)
        if os.path.exists(p):
            try:
                os.remove(p)
            except OSError:
                pass
    if force_gzip or len(data) > 1_000_000:
        name += ".gz"
        data = gzip.compress(data, compresslevel=9, mtime=0)
    with open(os.path.join(out, name), "wb") as f:
        f.write(data)
    print(f"  {name}: {n} rows, {len(data):,} bytes")
    return name, n


def build_projections(npi, out):
    df = pd.read_excel(os.path.join(npi, "public-data", "HrsaWorkforceProjections_2023_2038.xlsx"), header=1)
    names = {p for p, _ in PROFESSIONS}
    missing = names - set(df["Profession"].unique())
    if missing:
        sys.exit(f"HRSA profession(s) not found: {sorted(missing)}")
    df = df[df["Profession"].isin(names) & (df["Rurality"] == "Total")].copy()
    df["abbr"] = df["State"].map(lambda s: "US" if s == "Total" else STATES.get(s))
    unknown = df[df["abbr"].isna()]["State"].unique()
    if len(unknown):
        sys.exit(f"unknown HRSA state(s): {unknown}")
    df = df.sort_values(["Profession", "abbr", "Year"])
    # Percent Adequacy is blank when HRSA publishes no supply for the cell: kept blank, never zero.
    rows = [[r.abbr, r.Profession, "Total", int(r.Year), num(r.Supply), num(r.Demand), num(r.adq, 4)]
            for r in df.rename(columns={"Percent Adequacy": "adq"}).itertuples()]
    return write_csv(out, "workforce_projection.csv",
                     ["StateAbbr", "Profession", "Rurality", "Year", "Supply", "Demand", "Adequacy"], rows)


def build_wages(npi, out):
    z = zipfile.ZipFile(os.path.join(npi, "oesm25all.zip"))
    with z.open("oesm25all/all_data_M_2025.xlsx") as f:
        df = pd.read_excel(f, dtype=str)
    df.columns = [c.upper() for c in df.columns]
    socs = {s for _, s in PROFESSIONS} | set(EXTRA_WAGE_SOCS)
    df = df[df["OCC_CODE"].isin(socs) & (df["I_GROUP"] == "cross-industry") & (df["OWN_CODE"] == "1235")]
    state = df[df["AREA_TYPE"] == "2"].copy()
    state["abbr"] = state["AREA_TITLE"].map(STATES)
    state = state[state["abbr"].notna()]
    nat = df[df["AREA_TYPE"] == "1"].copy()
    nat["abbr"] = "US"
    both = pd.concat([nat, state]).sort_values(["OCC_CODE", "abbr"])

    def val(v):
        # '#' = at or above BLS's top-code ($239,200 a year, $115 an hour); '*' / '**' = not available.
        if v is None or pd.isna(v) or v in ("#", "*", "**"):
            return ""
        return v

    def note(med):
        if med == "#":
            return "top-coded"
        if med in ("*", "**") or med is None or pd.isna(med):
            return "not available"
        return ""

    rows = []
    for r in both.itertuples():
        rows.append([r.abbr, r.OCC_CODE, r.OCC_TITLE, val(r.TOT_EMP), val(r.H_PCT25), val(r.H_MEDIAN), val(r.H_PCT75),
                     val(r.A_PCT25), val(r.A_MEDIAN), val(r.A_PCT75), note(r.A_MEDIAN), 2025])
    return write_csv(out, "occupation_wage.csv",
                     ["StateAbbr", "SocCode", "Title", "Employment", "HourlyP25", "HourlyMedian", "HourlyP75",
                      "AnnualP25", "AnnualMedian", "AnnualP75", "MedianNote", "Year"], rows)


def build_bea(npi, out):
    df = pd.read_csv(os.path.join(npi, "public-data", "BeaRpp_State_2008_2024.csv"), encoding="latin1")
    df["Description"] = df["Description"].astype(str).str.strip()
    df["GeoName"] = df["GeoName"].astype(str).str.strip()
    cols = {"RPPs: All items": "AllItems", "RPPs: Goods": "Goods", "RPPs: Services: Housing": "Housing",
            "RPPs: Services: Utilities": "Utilities", "RPPs: Services: Other": "OtherServices"}
    df = df[df["Description"].isin(cols)]
    df["abbr"] = df["GeoName"].map(lambda s: "US" if s == "United States" else STATES.get(s))
    df = df[df["abbr"].notna()]
    years = [c for c in df.columns if c.isdigit()]
    rows = []
    for (abbr, ), g in df.groupby(["abbr"]):
        for y in years:
            vals = {cols[d]: g.loc[g["Description"] == d, y].iloc[0] for d in cols if (g["Description"] == d).any()}
            rows.append([abbr, int(y)] + [num(pd.to_numeric(vals.get(c), errors="coerce"), 3) for c in cols.values()])
    rows.sort(key=lambda r: (r[0], r[1]))
    return write_csv(out, "price_parity.csv",
                     ["StateAbbr", "Year", "AllItems", "Goods", "Housing", "Utilities", "OtherServices"], rows)


def build_cost_report(npi, out):
    c = pd.read_csv(os.path.join(npi, "CmsHospitalCostReport_2024.csv"), encoding="latin1", low_memory=False)
    cl, sal = "Contract Labor: Direct Patient Care", "Total Salaries (adjusted)"
    c = c[c["State Code"].isin(ABBRS)].copy()
    # A blank contract-labor line on a report that does list salaries means none was claimed: it counts as
    # no contract labor in the ratio, and ReportsWithContractLabor says how many reports had any.
    has_sal = c[sal].gt(0)
    c["_cl_in_ratio"] = c[cl].where(has_sal).fillna(0)
    rows = []
    for st, g in sorted(c.groupby("State Code")):
        hs = g[sal].gt(0)
        rows.append([st, len(g), int(hs.sum()), int(g[cl].gt(0).sum()), num(g[cl].sum()),
                     num(g.loc[hs, sal].sum()), num(g["_cl_in_ratio"].sum())])
    state_file = write_csv(out, "hospital_contract_labor_state.csv",
                           ["StateAbbr", "ReportCount", "ReportsWithSalaries", "ReportsWithContractLabor",
                            "ContractLaborDirectCare", "TotalSalaries", "ContractLaborOnSalariedReports"], rows)
    return state_file[0], state_file[1], {"hospitals": build_hospitals(npi, out)}


def _norm_county(name):
    """'St. Louis County', 'ST LOUIS', 'Saint Louis city' -> a comparable key; suffix words are dropped."""
    import re
    t = re.sub(r"[^a-z ]", "", str(name).lower().replace("saint", "st").replace("st.", "st"))
    words = [w for w in t.split() if w not in ("county", "parish", "borough", "municipality", "census", "area")]
    return "".join(words)


def _county_lookups(out, zip_dir):
    """ZIP -> county FIPS (the reduced ZIP table) and (state, normalised name) -> county FIPS (county_profile.csv)."""
    zips = pd.read_csv(os.path.join(zip_dir, "zip_place.csv.gz"), dtype=str)
    by_zip = dict(zip(zips["Zip"], zips["CountyFips"]))
    cp = pd.read_csv(os.path.join(out, "county_profile.csv"), dtype=str)
    by_name = {}
    ambiguous = set()
    for r in cp.itertuples():
        k = (r.StateAbbr, _norm_county(r.Name))
        if k in by_name:
            ambiguous.add(k)
        by_name[k] = r.CountyFips
    for k in ambiguous:
        del by_name[k]
    state_fips = {r.StateAbbr: r.CountyFips[:2] for r in cp.itertuples()}
    return by_zip, by_name, state_fips


def build_hospitals(npi, out):
    """One row per hospital (CMS provider number): the contract-labor and salary lines of its latest cost report.
    County: by ZIP through the reduced ZIP table, else by county name and state against county_profile.csv, else blank.
    A blank contract-labor value on a report is 'none claimed' and stays blank (never a zero)."""
    c = pd.read_csv(os.path.join(npi, "CmsHospitalCostReport_2024.csv"), encoding="latin1", low_memory=False, dtype={"Provider CCN": str, "Zip Code": str, "Medicare CBSA Number": str})
    c = c[c["State Code"].isin(ABBRS)].copy()
    c["_end"] = pd.to_datetime(c["Fiscal Year End Date"], errors="coerce")
    c["_sal"] = pd.to_numeric(c["Total Salaries (adjusted)"], errors="coerce").fillna(0)
    before = len(c)
    c = c.sort_values(["Provider CCN", "_end", "_sal"]).drop_duplicates("Provider CCN", keep="last")
    print(f"  hospitals: {before} reports, {len(c)} distinct provider numbers (latest fiscal year kept)")
    by_zip, by_name, _ = _county_lookups(out, _ZIP_DIR)
    # County -> CBSA, for a hospital whose report has no Medicare CBSA (blank = outside every metro and micro area).
    cbsa_of = {}
    cp_path = os.path.join(out, "county_profile.csv")
    if os.path.exists(cp_path):
        cp = pd.read_csv(cp_path, dtype=str, keep_default_na=False)
        cbsa_of = dict(zip(cp["CountyFips"], cp["CbsaCode"]))
    c["_begin"] = pd.to_datetime(c["Fiscal Year Begin Date"], errors="coerce")
    rows, via_zip, via_name, none = [], 0, 0, 0
    geo_src = {"cbsa": 0, "county": 0, "unknown": 0}
    differs = 0
    for _, r in c.sort_values("Provider CCN").iterrows():
        z = str(r["Zip Code"]) if not pd.isna(r["Zip Code"]) else ""
        z = z.strip()[:5].zfill(5) if z.strip()[:5].isdigit() else ""
        fips = by_zip.get(z, "")
        if fips:
            via_zip += 1
        else:
            fips = by_name.get((r["State Code"], _norm_county(r["County"])), "") if not pd.isna(r["County"]) else ""
            if fips:
                via_name += 1
            else:
                none += 1
        # The report's "Rural Versus Urban" is the Medicare payment class: many metro hospitals reclassify as rural
        # (42 CFR 412.103). Rural/urban here is geography: the Medicare CBSA (state rural codes are 99900 and above),
        # else the county's own CBSA (none = outside any metro or micro area = rural), else unknown. The payment class
        # is kept apart as MedicareRuralClass.
        medicare = {"R": "Rural", "U": "Urban"}.get(str(r["Rural Versus Urban"]).strip().upper()[:1], "")
        cbsa = "" if pd.isna(r["Medicare CBSA Number"]) else str(r["Medicare CBSA Number"]).strip()
        if cbsa.isdigit():
            ru = "Rural" if int(cbsa) >= 99900 else "Urban"
            geo_src["cbsa"] += 1
        elif fips and fips in cbsa_of:
            ru = "Urban" if cbsa_of[fips].strip() else "Rural"
            geo_src["county"] += 1
        else:
            ru = ""
            geo_src["unknown"] += 1
        if ru and medicare and ru != medicare:
            differs += 1
        rows.append([str(r["Provider CCN"]).zfill(6), r["Hospital Name"], r["City"], r["State Code"], fips, ru, medicare,
                     num(r["Number of Beds"]), num(r["FTE - Employees on Payroll"], 1),
                     num(r["Contract Labor: Direct Patient Care"]), num(r["Total Salaries (adjusted)"]),
                     "" if pd.isna(r["_begin"]) else r["_begin"].strftime("%Y-%m-%d"),
                     "" if pd.isna(r["_end"]) else r["_end"].strftime("%Y-%m-%d")])
    n = len(rows)
    print(f"  hospital county match: {via_zip} by ZIP, {via_name} by county name, {none} unmatched "
          f"({100.0 * (via_zip + via_name) / max(n, 1):.1f}% matched)")
    print(f"  hospital rural/urban: {geo_src['cbsa']} by Medicare CBSA, {geo_src['county']} by county CBSA, "
          f"{geo_src['unknown']} unknown; {differs} differ from the Medicare payment class")
    return write_csv(out, "hospital_contract_labor.csv",
                     ["Ccn", "Name", "City", "StateAbbr", "CountyFips", "RuralUrban", "MedicareRuralClass", "Beds", "Ftes",
                      "ContractLaborDirectCare", "TotalSalaries", "FiscalYearBegin", "FiscalYearEnd"], rows)


def pbj_quarter(path, cache):
    """Aggregates one quarter's file by state; the result is cached so an interrupted run can resume."""
    if cache and os.path.exists(cache):
        return pd.read_csv(cache, index_col=[0, 1])
    use = ["PROVNUM", "STATE", "CY_Qtr", "MDScensus", "Hrs_RN", "Hrs_RN_ctr", "Hrs_LPN", "Hrs_LPN_ctr",
           "Hrs_CNA", "Hrs_CNA_ctr"]
    sums, homes = [], []
    for chunk in pd.read_csv(path, encoding="latin1", usecols=use, chunksize=1_000_000,
                             dtype={"PROVNUM": str, "STATE": str, "CY_Qtr": str}, engine="c"):
        chunk = chunk[chunk["STATE"].isin(ABBRS)]
        sums.append(chunk.groupby(["STATE", "CY_Qtr"]).agg(
            rn=("Hrs_RN", "sum"), rn_c=("Hrs_RN_ctr", "sum"), lpn=("Hrs_LPN", "sum"), lpn_c=("Hrs_LPN_ctr", "sum"),
            cna=("Hrs_CNA", "sum"), cna_c=("Hrs_CNA_ctr", "sum"), days=("MDScensus", "sum")))
        homes.append(chunk[["STATE", "CY_Qtr", "PROVNUM"]].drop_duplicates())
    total = pd.concat(sums).groupby(level=[0, 1]).sum()
    h = pd.concat(homes).drop_duplicates().groupby(["STATE", "CY_Qtr"]).size()
    total["homes"] = h
    if cache:
        total.to_csv(cache)
    return total


def build_pbj(npi, out, cache_dir=None):
    parts = []
    for q in ["2025Q3", "2025Q4", "2026Q1", "2026Q2"]:
        path = os.path.join(npi, f"CmsPbjNurseStaffing_{q}.csv")
        print(f"  reading {os.path.basename(path)}", flush=True)
        cache = os.path.join(cache_dir, f"pbj_{q}.csv") if cache_dir else None
        parts.append(pbj_quarter(path, cache))
    allq = pd.concat(parts).sort_index()
    rows = [[st, q, int(r.homes), num(r.rn, 2), num(r.rn_c, 2), num(r.lpn, 2), num(r.lpn_c, 2),
             num(r.cna, 2), num(r.cna_c, 2), num(r.days)] for (st, q), r in allq.iterrows()]
    state_file = write_csv(out, "nursing_home_staffing_state.csv",
                           ["StateAbbr", "Quarter", "HomeCount", "RnHours", "RnContractHours", "LpnHours",
                            "LpnContractHours", "CnaHours", "CnaContractHours", "ResidentDays"], rows)
    return state_file[0], state_file[1], {"homes": build_pbj_homes(npi, out, cache_dir)}


def pbj_homes_quarter(path, cache):
    """One quarter's daily rows summed per nursing home (PROVNUM); cached so an interrupted run can resume."""
    if cache and os.path.exists(cache):
        return pd.read_csv(cache, dtype={"PROVNUM": str, "COUNTY_FIPS": str}, keep_default_na=False)
    use = ["PROVNUM", "PROVNAME", "CITY", "STATE", "COUNTY_FIPS", "CY_Qtr", "MDScensus", "Hrs_RN", "Hrs_RN_ctr",
           "Hrs_LPN", "Hrs_LPN_ctr", "Hrs_CNA", "Hrs_CNA_ctr"]
    sums = ["MDScensus", "Hrs_RN", "Hrs_RN_ctr", "Hrs_LPN", "Hrs_LPN_ctr", "Hrs_CNA", "Hrs_CNA_ctr"]
    parts = []
    for chunk in pd.read_csv(path, encoding="latin1", usecols=use, chunksize=1_000_000, engine="c",
                             dtype={"PROVNUM": str, "PROVNAME": str, "CITY": str, "STATE": str, "COUNTY_FIPS": str, "CY_Qtr": str}):
        chunk = chunk[chunk["STATE"].isin(ABBRS)]
        agg = {c: "sum" for c in sums}
        agg.update({"PROVNAME": "first", "CITY": "first", "STATE": "first", "COUNTY_FIPS": "first", "CY_Qtr": "first"})
        parts.append(chunk.groupby("PROVNUM").agg(agg))
    both = pd.concat(parts)
    agg = {c: "sum" for c in sums}
    agg.update({"PROVNAME": "first", "CITY": "first", "STATE": "first", "COUNTY_FIPS": "first", "CY_Qtr": "first"})
    total = both.groupby(level=0).agg(agg).reset_index().fillna("")
    if cache:
        total.to_csv(cache, index=False)
    return total


def build_pbj_homes(npi, out, cache_dir=None):
    """Nursing home x quarter: hours (RN, LPN, CNA, employee plus contract, and the contract part) and resident days
    summed over the quarter's daily rows. Name, city, state and county come from the file; the five-digit county FIPS is
    the state's FIPS prefix (from county_profile.csv) plus the file's three-digit county code."""
    _, _, state_fips = _county_lookups(out, _ZIP_DIR)
    rows = []
    for q in ["2025Q3", "2025Q4", "2026Q1", "2026Q2"]:
        path = os.path.join(npi, f"CmsPbjNurseStaffing_{q}.csv")
        print(f"  reading homes from {os.path.basename(path)}", flush=True)
        cache = os.path.join(cache_dir, f"pbj_homes_{q}.csv") if cache_dir else None
        t = pbj_homes_quarter(path, cache)
        for r in t.itertuples(index=False):
            cf = str(r.COUNTY_FIPS).strip()
            fips = (state_fips.get(r.STATE, "") + cf.zfill(3)) if cf.isdigit() and r.STATE in state_fips else ""
            rows.append([str(r.PROVNUM).zfill(6), r.PROVNAME, r.CITY, r.STATE, fips, q,
                         num(r.Hrs_RN, 2), num(r.Hrs_RN_ctr, 2), num(r.Hrs_LPN, 2), num(r.Hrs_LPN_ctr, 2),
                         num(r.Hrs_CNA, 2), num(r.Hrs_CNA_ctr, 2), num(r.MDScensus)])
    rows.sort(key=lambda x: (x[5], x[0]))
    print(f"  homes: {len({r[0] for r in rows})} distinct homes, {len(rows)} home-quarters; "
          f"{sum(1 for r in rows if r[4]) * 100.0 / max(len(rows), 1):.1f}% have a county")
    return write_csv(out, "nursing_home_staffing.csv",
                     ["ProviderNumber", "Name", "City", "StateAbbr", "CountyFips", "Quarter", "RnHours", "RnContractHours",
                      "LpnHours", "LpnContractHours", "CnaHours", "CnaContractHours", "ResidentDays"], rows)


def build_indeed(npi, out):
    df = pd.read_csv(os.path.join(npi, "public-data", "IndeedPostingsBySector_US.csv"))
    df = df[(df["variable"] == "total postings") & df["display_name"].isin(POSTING_SECTORS)].copy()
    df["date"] = pd.to_datetime(df["date"])
    last = df["date"].max()
    # Indeed publishes a 7-day trailing average per day. One point a week, counting back from the latest
    # day so the newest value is always on the chart.
    keep = df[((last - df["date"]).dt.days % 7) == 0].sort_values(["display_name", "date"])
    rows = [[r.display_name, "total", r.date.strftime("%Y-%m-%d"), num(r.indeed_job_postings_index, 1)]
            for r in keep.itertuples()]
    return write_csv(out, "postings_index.csv", ["Sector", "Series", "Date", "Index"], rows)


# ------------------------------------------------------------------------------------------- phase 2

DISCIPLINES = {"Primary Care": "Primary", "Dental Health": "Dental", "Mental Health": "Mental"}
GEOGRAPHIC_TYPES = {"Geographic HPSA", "High Needs Geographic HPSA"}
# Rural status of a county's designations: the most rural one wins, so a county with any rural designation reads rural.
RURAL_ORDER = ["Rural", "Partially Rural", "Non-Rural", "Unknown"]


def county_states(geo):
    """FIPS -> state abbreviation for the 50 states and DC, from the county list."""
    df = pd.read_csv(os.path.join(geo, "seed", "county.csv"), dtype=str)
    df = df[df["state"].isin(ABBRS)]
    return dict(zip(df["fips"], df["state"])), df


def build_hpsa(npi, out, geo):
    """One row per (county, discipline): the strongest live designation in it. Withdrawn and Proposed For
    Withdrawal designations are excluded (plan D10)."""
    fips_state, _ = county_states(geo)
    files = [os.path.join(npi, "HrsaHpsa.csv"),
             os.path.join(npi, "hrsa-extra", "HrsaHpsa_Dental.csv"),
             os.path.join(npi, "hrsa-extra", "HrsaHpsa_MentalHealth.csv")]
    cols = ["HPSA ID", "HPSA Discipline Class", "HPSA Status", "HPSA Score", "Designation Type", "Rural Status",
            "HPSA Designation Population", "Common State County FIPS Code", "HPSA Component Type Description"]
    frames = [pd.read_csv(f, usecols=cols, dtype=str, low_memory=False) for f in files]
    df = pd.concat(frames, ignore_index=True)
    print(f"  {len(df):,} designation components read; status: {df['HPSA Status'].value_counts().to_dict()}")
    df = df[df["HPSA Status"] == "Designated"].copy()
    df["Discipline"] = df["HPSA Discipline Class"].map(DISCIPLINES)
    df = df[df["Discipline"].notna()]
    df["fips"] = df["Common State County FIPS Code"].str.zfill(5)
    dropped = int((~df["fips"].isin(fips_state)).sum())
    df = df[df["fips"].isin(fips_state)]
    print(f"  {len(df):,} live components in the 50 states and DC ({dropped:,} dropped: territories or unknown county)")
    df["score"] = pd.to_numeric(df["HPSA Score"], errors="coerce")
    df["pop"] = pd.to_numeric(df["HPSA Designation Population"], errors="coerce")
    df["geographic"] = df["Designation Type"].isin(GEOGRAPHIC_TYPES)
    df["whole"] = df["geographic"] & (df["HPSA Component Type Description"] == "Single County")
    rows = []
    for (fips, disc), g in df.groupby(["fips", "Discipline"], sort=True):
        score = g["score"].max()
        # An HPSA is split into components (tracts, subdivisions); its population belongs to the HPSA, so count it once.
        pop = g.drop_duplicates("HPSA ID")["pop"].sum(min_count=1)
        statuses = set(g["Rural Status"].dropna())
        rural = next((r for r in RURAL_ORDER if r in statuses), "")
        # The badge and the map are about GEOGRAPHIC designations. A population-group or facility designation (an FQHC,
        # a rural health clinic, a prison, a low-income group) says a site or a group is underserved, not the county, so
        # its score is kept apart. Coverage is Whole when a geographic component is the single county, else Partial
        # (only tracts or county subdivisions).
        geo_g = g[g["geographic"]]
        geo_score = geo_g["score"].max() if len(geo_g) else float("nan")
        other = g[~g["geographic"]]["score"].max() if (~g["geographic"]).any() else float("nan")
        coverage = "" if not len(geo_g) else ("Whole" if geo_g["whole"].any() else "Partial")
        rows.append([fips, fips_state[fips], disc, num(score), "true" if g["geographic"].any() else "false",
                     num(geo_score), coverage, num(other), rural, str(g["HPSA ID"].nunique()), num(pop)])
    rows.sort(key=lambda r: (r[0], r[2]))
    return write_csv(out, "shortage_area_county.csv",
                     ["CountyFips", "StateAbbr", "Discipline", "MaxScore", "HasGeographic", "GeographicScore",
                      "GeographicCoverage", "OtherScore", "RuralStatus", "DesignationCount", "DesignatedPopulation"], rows)


def build_county_profile(geo, out):
    fips_state, county = county_states(geo)
    prof = pd.read_csv(os.path.join(geo, "seed", "county_profile.csv"), dtype=str).set_index("county_fips")
    rows = []
    for r in county.sort_values("fips").itertuples():
        p = prof.loc[r.fips] if r.fips in prof.index else None
        rows.append([r.fips, r.name, r.state, num(pd.to_numeric(r.population, errors="coerce")),
                     num(pd.to_numeric(r.latitude, errors="coerce"), 6), num(pd.to_numeric(r.longitude, errors="coerce"), 6),
                     r.cbsa_code if isinstance(r.cbsa_code, str) else "",
                     num(pd.to_numeric(p["median_gross_rent"], errors="coerce")) if p is not None else "",
                     num(pd.to_numeric(p["median_household_income"], errors="coerce")) if p is not None else ""])
    return write_csv(out, "county_profile.csv",
                     ["CountyFips", "Name", "StateAbbr", "Population", "Latitude", "Longitude", "CbsaCode",
                      "MedianGrossRent", "MedianHouseholdIncome"], rows)


def build_zip_place(geo, out):
    """The reduced ZIP table: every ZIP in the 50 states and DC with its place, centroid, population and county.
    Used by the seeder (real, residential ZIPs for the demo jobs) and by the API (ZIP -> county for a real job write,
    because the generated GeoLocation client's ZIP model carries no county)."""
    z = pd.read_csv(os.path.join(geo, "seed", "zip.csv.gz"), dtype=str)
    z = z[z["state"].isin(ABBRS) & z["county_fips"].notna()].copy()
    z["pop"] = pd.to_numeric(z["population"], errors="coerce")
    rows = []
    for r in z.sort_values("name").itertuples():
        usps = r.usps_city if isinstance(r.usps_city, str) and r.usps_city != r.city else ""
        rows.append([r.name, r.city, usps, r.state, num(pd.to_numeric(r.latitude), 5), num(pd.to_numeric(r.longitude), 5),
                     num(r.pop), "true" if r.is_residential == "true" else "false", r.county_fips])
    return write_csv(out, "zip_place.csv", ["Zip", "City", "UspsCity", "State", "Latitude", "Longitude", "Population",
                                            "IsResidential", "CountyFips"], rows, force_gzip=True)


# --- county geometry: Albers USA (d3's composite: lower 48 plus Alaska and Hawaii insets), then simplified paths

def _albers(rot, center, parallels, k, translate):
    import math
    p0, p1 = math.radians(parallels[0]), math.radians(parallels[1])
    sy0 = math.sin(p0)
    n = (sy0 + math.sin(p1)) / 2
    c = 1 + sy0 * (2 * n - sy0)
    r0 = math.sqrt(c) / n

    def raw(lam, phi):
        r = math.sqrt(max(c - 2 * n * math.sin(phi), 0)) / n
        return r * math.sin(lam * n), r0 - r * math.cos(lam * n)

    cx, cy = raw(math.radians(center[0]), math.radians(center[1]))

    def project(lon, lat):
        lam = (lon + rot + 180) % 360 - 180
        x, y = raw(math.radians(lam), math.radians(lat))
        return translate[0] + k * (x - cx), translate[1] - k * (y - cy)
    return project


def _albers_usa():
    k = 1070.0
    tx, ty = 480.0, 250.0
    lower = _albers(96, (-0.6, 38.7), (29.5, 45.5), k, (tx, ty))
    ak_k = k * 0.35
    alaska = _albers(154, (-2, 58.5), (55, 65), ak_k, (tx - 0.307 * k, ty + 0.201 * k))
    hawaii = _albers(157, (-3, 19.9), (8, 18), k, (tx - 0.205 * k, ty + 0.212 * k))
    e = 1e-6
    ak_box = (tx - 0.425 * k + e, ty + 0.120 * k + e, tx - 0.214 * k - e, ty + 0.234 * k - e)
    hi_box = (tx - 0.214 * k + e, ty + 0.166 * k + e, tx - 0.115 * k - e, ty + 0.234 * k - e)
    return lower, alaska, hawaii, ak_box, hi_box


def build_county_geometry(zip_path, web_out, geo):
    import shapefile
    import shapely
    from shapely.geometry import MultiPolygon, Polygon, box, shape

    fips_state, _ = county_states(geo)
    lower, alaska, hawaii, ak_box, hi_box = _albers_usa()
    with zipfile.ZipFile(zip_path) as z:
        names = {os.path.splitext(n)[1]: n for n in z.namelist()}
        r = shapefile.Reader(shp=io.BytesIO(z.read(names[".shp"])), dbf=io.BytesIO(z.read(names[".dbf"])),
                             shx=io.BytesIO(z.read(names[".shx"])))
    by_state = {}
    for rec, shp in zip(r.records(), r.shapes()):
        d = rec.as_dict()
        fips = d["GEOID"]
        abbr = fips_state.get(fips)
        if abbr is None:
            continue
        project = alaska if abbr == "AK" else hawaii if abbr == "HI" else lower
        polys = []
        parts = list(shp.parts) + [len(shp.points)]
        for a, b in zip(parts[:-1], parts[1:]):
            ring = [project(x, y) for x, y in shp.points[a:b]]
            if len(ring) >= 4:
                polys.append(Polygon(ring))
        geom = shapely.make_valid(shapely.union_all([p.buffer(0) for p in polys])) if polys else None
        if geom is None or geom.is_empty:
            continue
        if abbr == "AK":
            geom = geom.intersection(box(*ak_box))
        elif abbr == "HI":
            geom = geom.intersection(box(*hi_box))
        if geom.is_empty:
            continue
        by_state.setdefault(abbr, {})[fips] = geom

    total = 0
    os.makedirs(web_out, exist_ok=True)
    for stale in os.listdir(web_out):
        if stale.endswith(".json"):
            try:
                os.remove(os.path.join(web_out, stale))
            except OSError:
                pass
    counties = 0
    for abbr, geoms in sorted(by_state.items()):
        fips_list = sorted(geoms)
        coll = [geoms[f] for f in fips_list]
        minx = min(g.bounds[0] for g in coll)
        miny = min(g.bounds[1] for g in coll)
        maxx = max(g.bounds[2] for g in coll)
        maxy = max(g.bounds[3] for g in coll)
        scale = 1000.0 / max(maxx - minx, maxy - miny)
        scaled = [shapely.transform(g, lambda a: ((a - [minx, miny]) * scale) * [1, 1]) for g in coll]
        # y is already down in the projected space (d3 flips it), so no flip here.
        simple = shapely.coverage_simplify(scaled, 0.9)
        paths = {}
        for fips, g in zip(fips_list, simple):
            g = g if g is not None else None
            if g is None or g.is_empty:
                continue
            paths[fips] = _svg_path(g)
        w = round((maxx - minx) * scale)
        h = round((maxy - miny) * scale)
        payload = {"viewBox": [w, h], "counties": paths}
        data = json.dumps(payload, separators=(",", ":")).encode("utf-8")
        with open(os.path.join(web_out, f"{abbr}.json"), "wb") as f:
            f.write(data)
        gz = len(gzip.compress(data, 9, mtime=0))
        total += gz
        counties += len(paths)
    print(f"  {len(by_state)} state files, {counties} counties, {total:,} bytes gzipped in all")
    return "counties/", counties


def _svg_path(g):
    """Integer coordinates; the first point absolute, the rest relative, one subpath per ring."""
    from shapely.geometry import MultiPolygon
    polys = list(g.geoms) if hasattr(g, "geoms") else [g]
    out = []
    for poly in polys:
        if poly.geom_type != "Polygon":
            continue
        for ring in [poly.exterior, *poly.interiors]:
            pts = [(round(x), round(y)) for x, y in ring.coords[:-1]]
            dedup = [pts[0]]
            for p in pts[1:]:
                if p != dedup[-1]:
                    dedup.append(p)
            if len(dedup) < 3:
                continue
            seg = f"M{dedup[0][0]} {dedup[0][1]}l"
            prev = dedup[0]
            parts = []
            for p in dedup[1:]:
                parts.append(f"{p[0] - prev[0]} {p[1] - prev[1]}")
                prev = p
            out.append(seg + " ".join(parts).replace(" -", "-") + "z")
    return "".join(out)


BUILDERS = {
    "hrsa": ("hrsa-projections", build_projections),
    "bls": ("bls-oews", build_wages),
    "bea": ("bea-rpp", build_bea),
    "cost": ("cms-cost-report", build_cost_report),
    "pbj": ("cms-pbj", build_pbj),
    "indeed": ("indeed-postings", build_indeed),
    "hpsa": ("hrsa-hpsa", None),
    "countyprofile": ("census-county", None),
    "zip": ("geonames-zip", None),
    "counties": ("census-boundaries", None),
}


_ZIP_DIR = None  # set by main(): where zip_place.csv.gz lives


def default_dirs():
    root = os.path.normpath(os.path.join(HERE, "..", ".."))
    return {
        "": DEFAULT_OUT,
        "zip": os.path.join(root, "src", "Nullref.LocumTenens.Infrastructure", "Resources"),
        "web": os.path.join(root, "src", "Nullref.LocumTenens.Website", "public", "market", "counties"),
    }


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--npi", default=r"D:\npi")
    ap.add_argument("--geo", default=r"D:\geo")
    ap.add_argument("--boundaries", default=None,
                    help="the Census county cartographic boundary zip (default <geo>/boundaries/cb_2024_us_county_5m.zip)")
    ap.add_argument("--out", default=DEFAULT_OUT)
    ap.add_argument("--zip-out", default=None, help="where zip_place.csv.gz goes (an embedded resource in Infrastructure)")
    ap.add_argument("--web-out", default=None, help="where the county geometry files go (Website/public/market/counties)")
    ap.add_argument("--cache", default=None, help="folder for per-quarter PBJ partial results (lets a long run resume)")
    ap.add_argument("--only", nargs="*", choices=sorted(BUILDERS))
    a = ap.parse_args()
    dirs = default_dirs()
    dirs[""] = a.out
    if a.zip_out:
        dirs["zip"] = a.zip_out
    if a.web_out:
        dirs["web"] = a.web_out
    os.makedirs(a.out, exist_ok=True)
    global _ZIP_DIR
    _ZIP_DIR = dirs['zip']
    boundaries = a.boundaries or os.path.join(a.geo, "boundaries", "cb_2024_us_county_5m.zip")

    built = {}
    for k, (key, fn) in BUILDERS.items():
        if a.only and k not in a.only:
            continue
        print(f"[{k}] {SOURCES[key]['name']}")
        if k == "pbj":
            built[key] = fn(a.npi, a.out, a.cache)
        elif k == "hpsa":
            built[key] = build_hpsa(a.npi, a.out, a.geo)
        elif k == "countyprofile":
            built[key] = build_county_profile(a.geo, a.out)
        elif k == "zip":
            built[key] = build_zip_place(a.geo, dirs["zip"])
        elif k == "counties":
            built[key] = build_county_geometry(boundaries, dirs["web"], a.geo)
        else:
            built[key] = fn(a.npi, a.out)

    # manifest.json: always lists every source that has been built; rowCount/file come from what is on disk.
    old = {}
    mp = os.path.join(a.out, "manifest.json")
    if os.path.exists(mp):
        with open(mp, encoding="utf-8") as f:
            old = {m["key"]: m for m in json.load(f)}
    manifest = []
    extras = {}
    for key, s in SOURCES.items():
        folder = dirs.get(s.get("dir", ""), a.out)
        if key in built:
            rc = built[key][1]
            file = built[key][0] if s.get("dir") != "web" else s["file"]
            if len(built[key]) > 2:
                extras[key] = {n: {"file": f, "rowCount": c} for n, (f, c) in built[key][2].items()}
        elif key in old:
            rc, file = old[key]["rowCount"], old[key]["file"]
        else:
            file = next((f for f in (s["file"], s["file"] + ".gz") if os.path.exists(os.path.join(folder, f))), None)
            if file is None or s.get("dir") == "web":
                continue
            op = gzip.open if file.endswith(".gz") else open
            with op(os.path.join(folder, file), "rt", encoding="utf-8") as f:
                rc = sum(1 for _ in f) - 1
        entry = {"key": key, **{k: v for k, v in s.items() if k not in ("file", "dir")}, "file": file, "rowCount": rc}
        extra = extras.get(key) or (old.get(key) or {}).get("extraFiles")
        if extra:
            entry["extraFiles"] = extra
        manifest.append(entry)
    with open(mp, "w", encoding="utf-8", newline="\n") as f:
        json.dump(manifest, f, indent=2, ensure_ascii=False)
        f.write("\n")
    print("manifest.json:", ", ".join(f"{m['key']}={m['rowCount']}" for m in manifest))


if __name__ == "__main__":
    main()
