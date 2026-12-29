#!/usr/bin/env python3
"""Builds the LocumTenens platform technical documentation.

    python build.py            # build every page, then verify the whole site
    python build.py --check    # verify only, write nothing
    python build.py --stale    # list pages whose source files changed since BASELINE
    python build.py --notes    # list every <!-- MAINT: ... --> note left in the parts

Reads one body fragment per page from parts/<slug>.html and wraps it in the
shared shell (top bar, sidebar navigation, on-page TOC placeholder, "sources
for this page" panel, prev/next links, footer). Output goes to the PARENT
directory, one .html per page, with CRLF line endings (root .gitattributes).

This script owns the page shell, the navigation and the verifier ONLY. It
never writes ../assets/ -- the stylesheet, the script and the SVG diagrams are
hand-authored source and are edited in place.

The layout, conventions and verifier are deliberately the same as the
the sister platform tech-docs builder (the sister platform's repository\
tech-docs\\_src\\build.py), so the two sites can be maintained the same way.
What this one adds: per-page source lists, --stale and --notes. See
../AGENTS.md for the full maintenance guide.
"""

import os
import re
import subprocess
import sys
import xml.etree.ElementTree as ET
from html.parser import HTMLParser

SRC = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.abspath(os.path.join(SRC, os.pardir))
REPO = os.path.abspath(os.path.join(OUT, os.pardir, os.pardir))

# ----------------------------------------------------------------- revision
# Bump VERSION/BUILT on every content pass. BASELINE is the git commit the
# content was last checked against: `--stale` diffs each page's sources from
# it. After updating the pages a change affected, move BASELINE to the commit
# you verified against.
VERSION = "1.0"
BUILT = "26 September 2026"
# "initial" means the repository's root commit (history was squashed to one commit).
BASELINE = "initial"

# (slug, nav number, nav title, <title> text, sources)
# Order defines prev/next. Adding a page = a row here + parts/<slug>.html + a
# NAV_GROUPS entry. `sources` are repo-relative paths (files or folders) the
# page describes; they are listed on the page and drive --stale.
PAGES = [
    ("index", "00", "Introduction", "Introduction", [
        "src/AGENTS.md",
        "src/LocumTenens.slnx",
    ]),
    ("architecture", "01", "Architecture", "Architecture", [
        "src/LocumTenens.slnx",
        "src/Directory.Packages.props",
        "src/Nullref.LocumTenens.WebsiteApi/Startup.cs",
    ]),
    ("applications", "02", "Projects &amp; Runnables", "Projects and Runnables", [
        "src/LocumTenens.slnx",
        "src/Directory.Packages.props",
        "src/global.json",
        "src/Nullref.LocumTenens.WebsiteApi/appsettings.json",
        "src/Nullref.LocumTenens.Website/package.json",
    ]),
    ("data-layer", "03", "Data Layer", "Data Layer", [
        "src/Nullref.LocumTenens.Domain.Types",
        "src/Nullref.LocumTenens.DataStorage",
        "src/Nullref.LocumTenens.DataStorage.Migrations",
    ]),
    ("service-layer", "04", "Service Layer", "Service Layer", [
        "src/Nullref.LocumTenens.DataStorage.Services.Core",
        "src/Nullref.LocumTenens.Infrastructure",
    ]),
    ("api", "05", "REST API", "REST API", [
        "src/Nullref.LocumTenens.WebsiteApi",
        "src/Nullref.LocumTenens.Website/openapi.json",
    ]),
    ("api-reference", "05b", "Endpoint Reference", "Endpoint Reference", [
        "src/Nullref.LocumTenens.WebsiteApi/Controllers",
    ]),
    ("web-app", "06", "Web Application", "Web Application", [
        "src/Nullref.LocumTenens.Website/src",
        "src/Nullref.LocumTenens.Website/package.json",
        "src/Nullref.LocumTenens.Website/vite.config.ts",
    ]),
    ("seo-search", "07", "SEO URLs &amp; Search", "SEO URLs, Job Search and Geolocation", [
        "src/Nullref.LocumTenens.Infrastructure/SeoSlug.cs",
        "src/Nullref.LocumTenens.DataStorage.Services.Core/Resolvers",
        "src/Nullref.LocumTenens.DataStorage.Services.Core/Features/Job",
        "src/Nullref.LocumTenens.DataStorage.Services.Core/Features/Location",
        "src/Nullref.LocumTenens.DataStorage.Migrations/CalcDistanceFunction.cs",
        "src/Nullref.LocumTenens.Website/src/lib/seo.ts",
        "src/Nullref.LocumTenens.Website/src/lib/jobSearch.ts",
        "src/Nullref.LocumTenens.Website/src/pages/SeoResultsPage.tsx",
    ]),
    ("hiring-workflow", "08", "Hiring Workflow", "Hiring Workflow and Messaging", [
        "src/Nullref.LocumTenens.DataStorage.Services.Core/Features/JobApplication",
        "src/Nullref.LocumTenens.DataStorage.Services.Core/Features/Interview",
        "src/Nullref.LocumTenens.DataStorage.Services.Core/Features/Offer",
        "src/Nullref.LocumTenens.DataStorage.Services.Core/Features/JobTemplate",
        "src/Nullref.LocumTenens.DataStorage.Services.Core/Features/FacilityUser",
        "src/Nullref.LocumTenens.DataStorage.Services.Core/Features/Analytics",
        "src/Nullref.LocumTenens.DataStorage.Services.Core/Features/Message",
        "src/Nullref.LocumTenens.DataStorage.Services.Core/Features/Notification",
    ]),
    ("clinician-profile", "09", "Resume &amp; Credentials", "Resume Parsing, Credentials and Profiles", [
        "src/Nullref.LocumTenens.DataStorage.Services.Core/Features/ClinicianDocument",
        "src/Nullref.LocumTenens.DataStorage.Services.Core/Features/ClinicianCredential",
        "src/Nullref.LocumTenens.DataStorage.Services.Core/Features/Clinician",
        "src/Nullref.LocumTenens.Website/src/pages/clinician/ResumePage.tsx",
        "src/Nullref.LocumTenens.Website/src/pages/clinician/CredentialsPage.tsx",
        "src/Nullref.LocumTenens.Website/src/pages/ClinicianProfilePage.tsx",
    ]),
    ("security", "10", "Identity &amp; Security", "Identity and Security", [
        "src/Nullref.LocumTenens.Infrastructure/PasswordHasher.cs",
        "src/Nullref.LocumTenens.Infrastructure/PasswordPolicy.cs",
        "src/Nullref.LocumTenens.DataStorage.Services.Core/Features/Auth",
        "src/Nullref.LocumTenens.WebsiteApi/Startup.cs",
        "src/Nullref.LocumTenens.WebsiteApi/Middleware",
        "src/Nullref.LocumTenens.WebsiteApi/ServiceInstallers/RateLimiterInstaller.cs",
        "src/Nullref.LocumTenens.Website/src/auth/auth.tsx",
        "src/Nullref.LocumTenens.Website/src/lib/api.ts",
        "src/Nullref.LocumTenens.Infrastructure/SecureToken.cs",
        "src/Nullref.LocumTenens.DataStorage.Services.Core/Features/FacilityUser",
        "src/Nullref.LocumTenens.DataStorage.Services.Core/Features/JobApplication",
        "src/Nullref.LocumTenens.DataStorage.Services.Core/Features/Facility",
        "src/Nullref.LocumTenens.WebsiteApi/Controllers",
    ]),
    ("data-seeding", "11", "Seed Data &amp; Environments", "Seed Data and Environments", [
        "src/Nullref.LocumTenens.MockData",
        "src/Nullref.LocumTenens.MockData.TestHarness",
    ]),
    ("testing", "12", "Testing Strategy", "Testing Strategy", [
        "src/Nullref.LocumTenens.DataStorage.Services.Core.Tests",
        "src/Nullref.LocumTenens.WebsiteApi.Tests",
        "src/Nullref.LocumTenens.WebsiteApi.ValidatorTests",
        "src/Nullref.LocumTenens.Website/smoke",
        "src/Nullref.LocumTenens.Website/e2e",
    ]),
    ("deployment", "13", "Build &amp; Deployment", "Build and Deployment", [
        "deploy-private",
    ]),
    ("conventions", "14", "Engineering Conventions", "Engineering Conventions", [
        "src/AGENTS.md",
        "src/Nullref.LocumTenens.WebsiteApi.ValidatorTests",
    ]),
    ("backlog", "15", "Known Gaps &amp; Risks", "Known Gaps and Risks", [
        "src/AGENTS.md",
    ]),
    ("maintaining", "16", "Maintaining These Docs", "Maintaining These Docs", [
        "documentation/tech-docs/_src",
        "documentation/tech-docs/AGENTS.md",
        "documentation/shots",
    ]),
]

NAV_GROUPS = [
    ("Orientation",        ["index", "architecture", "applications"]),
    ("Platform layers",    ["data-layer", "service-layer", "api", "api-reference", "web-app"]),
    ("Feature subsystems", ["seo-search", "hiring-workflow", "clinician-profile", "security"]),
    ("Delivery",           ["data-seeding", "testing", "deployment", "conventions"]),
    ("Status",             ["backlog", "maintaining"]),
]

BRAND_MARK = (
    '<svg class="brand-mark" viewBox="0 0 32 32" aria-hidden="true">'
    '<rect width="32" height="32" rx="7" fill="#0077c8"/>'
    '<path d="M10 8h4.2v12.4H23V24H10z" fill="#ffffff"/>'
    '<circle cx="23.5" cy="10.5" r="2.6" fill="#fab300"/>'
    "</svg>"
)

SHELL = """<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>{title} &middot; LocumTenens Platform Documentation</title>
<meta name="description" content="{desc}">
<meta name="generator" content="LocumTenens tech-docs builder {version}">
<link rel="icon" href="data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 32 32'%3E%3Crect width='32' height='32' rx='7' fill='%230077C8'/%3E%3Cpath d='M10 8h4.2v12.4H23V24H10z' fill='%23FFFFFF'/%3E%3C/svg%3E">
<link rel="preconnect" href="https://fonts.googleapis.com">
<link rel="preconnect" href="https://fonts.gstatic.com" crossorigin>
<link href="https://fonts.googleapis.com/css2?family=Inter:wght@400;500;600;700;800&amp;family=JetBrains+Mono:wght@400;500;600&amp;display=swap" rel="stylesheet">
<link rel="stylesheet" href="assets/styles.css">
</head>
<body>
<!-- GENERATED by documentation/tech-docs/_src/build.py from _src/parts/{slug}.html. Do not edit this file. -->

<header class="topbar">
  <button class="nav-toggle" type="button" aria-expanded="false" aria-controls="site-nav">Menu</button>
  <a class="brand" href="index.html">
    {mark}
    <span class="brand-text">
      <span class="brand-name">LocumTenens<span class="brand-dot">.com</span> Platform</span>
      <span class="brand-sub">Technical Documentation</span>
    </span>
  </a>
  <div class="topbar-meta">
    <span class="chip">Rev <strong>{version}</strong></span>
    <span class="chip">{built}</span>
    <span class="chip">.NET <strong>10</strong> &middot; React <strong>18</strong></span>
  </div>
</header>

<div class="shell">
  <nav class="sidebar" id="site-nav" aria-label="Documentation sections">
{nav}
  </nav>

  <main class="main">
    <div class="page">
      <article>
{body}
{sources}
{pagenav}
      </article>
      <aside class="toc" aria-label="On this page"><div class="toc-title">On this page</div></aside>
    </div>
    <footer class="docs-foot">
      <p><strong>LocumTenens platform</strong> &mdash; internal technical documentation for software developers and architects.</p>
      <p>Revision {version} &middot; {built} &middot; verified against commit <code>{baseline_short}</code>. Where a repository document and the code disagree, the code is treated as authoritative and the conflict is recorded in <a href="backlog.html#doc-drift">Known Gaps &amp; Risks</a>.</p>
      <p>Generated by <code>documentation/tech-docs/_src/build.py</code>. Edit <code>_src/parts/{slug}.html</code> and rebuild &mdash; see <a href="maintaining.html">Maintaining These Docs</a>.</p>
    </footer>
  </main>
</div>

<script src="assets/docs.js"></script>
</body>
</html>
"""

VOID = {"area", "base", "br", "col", "embed", "hr", "img",
        "input", "link", "meta", "source", "track", "wbr"}

SVG_PRESENTATION = ("fill", "stroke", "stroke-width", "stroke-dasharray", "font-size",
                    "font-family", "font-weight", "font-style", "letter-spacing",
                    "text-transform", "marker-end", "marker-start", "rx", "opacity")


# --------------------------------------------------------------------- build

def build_nav(current):
    titles = {p[0]: (p[1], p[2]) for p in PAGES}
    out = []
    for group, slugs in NAV_GROUPS:
        out.append("    <h4>%s</h4>" % group)
        out.append("    <ul>")
        for slug in slugs:
            num, title = titles[slug]
            cls = ' class="active"' if slug == current else ""
            aria = ' aria-current="page"' if slug == current else ""
            out.append('      <li><a href="%s.html"%s%s><span class="num">%s</span>'
                       "<span>%s</span></a></li>" % (slug, cls, aria, num, title))
        out.append("    </ul>")
    return "\n".join(out)


def build_pagenav(i):
    prev_p = PAGES[i - 1] if i > 0 else None
    next_p = PAGES[i + 1] if i < len(PAGES) - 1 else None
    parts = ['        <nav class="page-nav" aria-label="Adjacent sections">']
    if prev_p:
        parts.append('          <a class="prev" href="%s.html"><span class="dir">&larr; Previous</span>'
                     '<span class="ttl">%s</span></a>' % (prev_p[0], prev_p[2]))
    if next_p:
        parts.append('          <a class="next" href="%s.html"><span class="dir">Next &rarr;</span>'
                     '<span class="ttl">%s</span></a>' % (next_p[0], next_p[2]))
    parts.append("        </nav>")
    return "\n".join(parts)


def build_sources(sources):
    if not sources:
        return ""
    items = "\n".join('            <li><code>%s</code></li>' % s for s in sources)
    return ('        <details class="sources">\n'
            '          <summary>Sources for this page</summary>\n'
            '          <p>Everything above was checked against these paths at commit '
            '<code>%s</code>. When any of them change, re-read this page '
            '(<code>build.py --stale</code> lists it).</p>\n'
            '          <ul>\n%s\n          </ul>\n'
            '        </details>' % (BASELINE[:8], items))


def meta_description(body):
    m = re.search(r'<p class="lede">(.*?)</p>', body, re.S)
    text = m.group(1) if m else "Technical documentation for the LocumTenens platform."
    text = re.sub(r"<[^>]+>", "", text)
    text = re.sub(r"\s+", " ", text).strip()
    return text[:180].replace('"', "&quot;")


def build():
    problems = []
    written = []
    nav_listed = [s for _g, slugs in NAV_GROUPS for s in slugs]
    defined = [p[0] for p in PAGES]
    for slug in defined:
        if slug not in nav_listed:
            problems.append("PAGES has %r but no NAV_GROUPS entry lists it" % slug)
    for slug in nav_listed:
        if slug not in defined:
            problems.append("NAV_GROUPS lists %r but PAGES does not define it" % slug)
    if len(set(nav_listed)) != len(nav_listed):
        problems.append("NAV_GROUPS lists a page twice")

    for i, (slug, _num, _navt, title, sources) in enumerate(PAGES):
        frag = os.path.join(SRC, "parts", slug + ".html")
        if not os.path.exists(frag):
            problems.append("missing fragment: _src/parts/%s.html" % slug)
            continue
        with open(frag, "r", encoding="utf-8") as fh:
            body = fh.read()
        html = SHELL.format(
            title=title, slug=slug, desc=meta_description(body), mark=BRAND_MARK,
            version=VERSION, built=BUILT, baseline_short=BASELINE[:8],
            nav=build_nav(slug), body=body.rstrip("\n"),
            sources=build_sources(sources), pagenav=build_pagenav(i),
        )
        path = os.path.join(OUT, slug + ".html")
        with open(path, "w", encoding="utf-8", newline="\r\n") as fh:
            fh.write(html)
        written.append((slug, len(html)))

    for slug, size in written:
        print("  built %-18s %6.1f KB" % (slug, size / 1024.0))
    print("  %d pages -> %s" % (len(written), OUT))
    return problems


# --------------------------------------------------------------------- verify

class PageParser(HTMLParser):
    def __init__(self):
        HTMLParser.__init__(self, convert_charrefs=True)
        self.stack = []
        self.errors = []
        self.ids = set()
        self.links = []
        self.images = []
        self.h1 = 0

    def handle_starttag(self, tag, attrs):
        d = dict(attrs)
        if "id" in d:
            if d["id"] in self.ids:
                self.errors.append("duplicate id %r" % d["id"])
            self.ids.add(d["id"])
        if tag == "h1":
            self.h1 += 1
        if tag == "a" and "href" in d:
            self.links.append(d["href"])
        if tag == "img":
            self.images.append(d.get("src"))
            if not d.get("alt"):
                self.errors.append("img without alt: %s" % d.get("src"))
        if tag not in VOID:
            self.stack.append((tag, self.getpos()))

    def handle_endtag(self, tag):
        if tag in VOID:
            return
        if not self.stack:
            self.errors.append("stray </%s> at %s" % (tag, self.getpos()))
            return
        if self.stack[-1][0] != tag:
            self.errors.append("mismatched </%s> at %s (open <%s> from %s)"
                               % (tag, self.getpos(), self.stack[-1][0], self.stack[-1][1]))
            for i in range(len(self.stack) - 1, -1, -1):
                if self.stack[i][0] == tag:
                    del self.stack[i:]
                    return
            return
        self.stack.pop()


def check_svg(path):
    problems = []
    raw = open(path, "r", encoding="utf-8").read()
    name = os.path.basename(path)

    # Named HTML entities are NOT defined in SVG/XML: &mdash; &rarr; &nbsp; blank
    # the whole diagram. Use the literal character or a numeric reference.
    illegal = sorted(set(m for m in re.findall(r"&([A-Za-z][A-Za-z0-9]*);", raw)
                         if m not in ("amp", "lt", "gt", "quot", "apos")))
    if illegal:
        problems.append("%s: named entities are invalid in SVG: %s"
                        % (name, ", ".join("&%s;" % e for e in illegal)))
    try:
        ET.parse(path)
    except ET.ParseError as exc:
        problems.append("%s: not well-formed XML: %s" % (name, exc))

    if 'role="img"' not in raw or "<title" not in raw or "<desc" not in raw:
        problems.append("%s: needs role=\"img\", <title> and <desc> for accessibility" % name)

    # A CSS rule in <style> BEATS a presentation attribute on the same element.
    head, sep, body = raw.partition("</defs>")
    if not sep:
        head, sep, body = raw.partition("</style>")
    css_props = {}
    for cls, decls in re.findall(r"\.([A-Za-z][\w-]*)\s*\{([^}]*)\}", head + sep):
        props = {d.split(":", 1)[0].strip() for d in decls.split(";") if ":" in d}
        css_props.setdefault(cls, set()).update(props)
    for tag in re.findall(r"<(?:text|tspan|rect|path|line|circle|polyline|polygon|ellipse)\b[^>]*>", body):
        cm = re.search(r'class="([^"]+)"', tag)
        if not cm:
            continue
        owned = set()
        for cls in cm.group(1).split():
            owned |= css_props.get(cls, set())
        clashes = [p for p in SVG_PRESENTATION
                   if p in owned and re.search(r'\s%s="' % re.escape(p), tag)]
        if clashes:
            problems.append("%s: class=%r also sets %s as an attribute -- the CSS rule wins; "
                            "use style=\"...\" instead" % (name, cm.group(1), "/".join(clashes)))
    return problems


def verify():
    problems = []
    pages = {}
    used_svgs = set()

    for slug, _n, _nt, _t, _s in PAGES:
        name = slug + ".html"
        path = os.path.join(OUT, name)
        if not os.path.exists(path):
            problems.append("output missing: %s" % name)
            continue
        p = PageParser()
        p.feed(open(path, "r", encoding="utf-8").read())
        p.close()
        if p.stack:
            p.errors.append("unclosed tags: %s" % [t for t, _ in p.stack])
        if p.h1 != 1:
            p.errors.append("expected exactly one <h1>, found %d" % p.h1)
        pages[name] = p
        problems += ["%s: %s" % (name, e) for e in p.errors]

    for name, p in pages.items():
        for href in p.links:
            if href.startswith(("http://", "https://", "mailto:", "data:")):
                continue
            if href.startswith("#"):
                if href[1:] and href[1:] not in p.ids:
                    problems.append("%s: dangling anchor %s" % (name, href))
                continue
            target, _, frag = href.partition("#")
            if target and not os.path.exists(os.path.join(OUT, target)):
                problems.append("%s: link target missing: %s" % (name, target))
            elif frag and target in pages and frag not in pages[target].ids:
                problems.append("%s: dangling anchor %s" % (name, href))
        for src in p.images:
            if not src:
                continue
            if not os.path.exists(os.path.normpath(os.path.join(OUT, src))):
                problems.append("%s: image missing: %s" % (name, src))
            if src.startswith("assets/diagrams/"):
                used_svgs.add(os.path.basename(src))

    diagrams = os.path.join(OUT, "assets", "diagrams")
    svgs = sorted(f for f in os.listdir(diagrams) if f.endswith(".svg")) \
        if os.path.isdir(diagrams) else []
    for f in svgs:
        problems += check_svg(os.path.join(diagrams, f))
        if f not in used_svgs:
            problems.append("diagram not referenced by any page: assets/diagrams/%s" % f)

    text_ext = (".html", ".css", ".js", ".svg", ".py", ".bat", ".md")
    for root, _dirs, files in os.walk(OUT):
        for f in files:
            if not f.endswith(text_ext):
                continue
            path = os.path.join(root, f)
            data = open(path, "rb").read()
            if data.replace(b"\r\n", b"").count(b"\n"):
                problems.append("not CRLF: %s" % os.path.relpath(path, OUT).replace(os.sep, "/"))

    print("  verified %d pages, %d diagrams" % (len(pages), len(svgs)))
    return problems


# ---------------------------------------------------------------- maintenance

def stale():
    """Pages whose listed sources differ between BASELINE and the working tree."""
    base = BASELINE
    if base == "initial":
        base = subprocess.check_output(["git", "rev-list", "--max-parents=0", "HEAD"], cwd=REPO, text=True).split()[0]
    print("  comparing each page's sources with %s (and uncommitted changes)\n" % BASELINE[:8])
    any_stale = False
    for slug, _n, _nt, title, sources in PAGES:
        existing = [s for s in sources if os.path.exists(os.path.join(REPO, s))]
        missing = [s for s in sources if s not in existing]
        changed = []
        if existing:
            try:
                out = subprocess.run(
                    ["git", "diff", "--name-only", base, "--"] + existing,
                    cwd=REPO, capture_output=True, text=True, check=True).stdout
                changed = [l for l in out.splitlines() if l.strip()]
            except (OSError, subprocess.CalledProcessError) as exc:
                print("  git failed: %s" % exc)
                return 1
        if changed or missing:
            any_stale = True
            print("  %s.html  (%s)" % (slug, re.sub("&amp;", "&", title)))
            for c in changed[:25]:
                print("      changed: %s" % c)
            if len(changed) > 25:
                print("      ... and %d more" % (len(changed) - 25))
            for m in missing:
                print("      MISSING source path (renamed/deleted?): %s" % m)
    if not any_stale:
        print("  nothing has changed under any page's sources since the baseline.")
    return 0


def notes():
    total = 0
    for slug, *_rest in PAGES:
        frag = os.path.join(SRC, "parts", slug + ".html")
        if not os.path.exists(frag):
            continue
        text = open(frag, "r", encoding="utf-8").read()
        found = re.findall(r"<!--\s*MAINT:(.*?)-->", text, re.S)
        if found:
            print("\n  parts/%s.html" % slug)
            for n in found:
                total += 1
                print("    - " + re.sub(r"\s+", " ", n).strip())
    print("\n  %d maintenance note(s)." % total)
    return 0


def main():
    if "--stale" in sys.argv:
        return stale()
    if "--notes" in sys.argv:
        return notes()
    check_only = "--check" in sys.argv
    problems = [] if check_only else build()
    problems += verify()
    if problems:
        print("\nFAILED - %d problem(s):" % len(problems))
        for p in problems:
            print("  * %s" % p)
        return 1
    print("\nOK - no problems found.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
