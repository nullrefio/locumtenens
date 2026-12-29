#!/usr/bin/env python3
"""Regenerates the endpoint catalog on the Endpoint Reference page from the controllers.

    python tools/endpoints.py            # print the catalog and the per-controller counts
    python tools/endpoints.py --write    # replace the generated block in parts/api-reference.html

Run from documentation/tech-docs/_src. Reads every *Controller.cs under
src/Nullref.LocumTenens.WebsiteApi/Controllers and extracts, for each action: the HTTP verb,
the route (resolving the controller's `internal const string` path segments, including
concatenated ones), the action name, the access decision (action attribute, else the
controller's class-level attribute) and the [SwaggerOperation] summary.

Only the text between the BEGIN/END GENERATED markers in parts/api-reference.html is
replaced; everything else on that page is hand-written. After --write, rebuild the site and
update the endpoint counts quoted elsewhere (index, architecture, api, system-context.svg,
layers.svg) if the total moved -- the script prints it.

Deliberately regex-based and dependency-free, like build.py. If a controller starts using a
routing shape it does not understand, an action is printed with a '?' access or an
unresolved route; fix the regex rather than hand-editing the generated block.
"""

import glob
import html
import os
import re
import sys

SRC = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
REPO = os.path.abspath(os.path.join(SRC, os.pardir, os.pardir, os.pardir))
CONTROLLERS = os.path.join(REPO, "src", "Nullref.LocumTenens.WebsiteApi", "Controllers")
PAGE = os.path.join(SRC, "parts", "api-reference.html")
BEGIN = "<!-- BEGIN GENERATED ENDPOINTS: tools/endpoints.py --write -->"
END = "<!-- END GENERATED ENDPOINTS -->"

VERB_BADGE = {"GET": "b-get", "POST": "b-post", "PUT": "b-put", "DELETE": "b-delete", "PATCH": "b-put"}


def resolve_consts(text):
    raw = dict(re.findall(r'internal const string (\w+)\s*=\s*([^;]+);', text))
    out = {}

    def value(name, depth=0):
        if name in out:
            return out[name]
        expr = raw.get(name)
        if expr is None or depth > 10:
            return None
        parts = [p.strip() for p in expr.split("+")]
        acc = ""
        for p in parts:
            if p.startswith('"') and p.endswith('"'):
                acc += p[1:-1]
            else:
                v = value(p, depth + 1)
                if v is None:
                    return None
                acc += v
        out[name] = acc
        return acc

    for n in raw:
        value(n)
    return out


def access(attr_text):
    if "FacilityRole" in attr_text:
        return "facility"
    if "ClinicianRole" in attr_text:
        return "clinician"
    if "AllowAnonymous" in attr_text:
        return "anonymous"
    if "Authorize" in attr_text:
        return "any signed-in"
    return "?"


def parse(path):
    text = open(path, encoding="utf-8-sig").read()
    consts = resolve_consts(text)
    base = consts.get("ControllerMainPath", "?")
    cls = re.search(r"((?:\[[^\]]*\]\s*)+)public (?:sealed )?class \w+", text)
    cls_access = access(" ".join(re.findall(r"\[(Authorize[^\]]*|AllowAnonymous)\]", cls.group(1)))) \
        if cls else "?"
    actions = []
    for m in re.finditer(r"((?:[ \t]*\[[^\n]*\][ \t]*\r?\n)+)[ \t]*public async Task<[^\n]*?>\s+(\w+)\(", text):
        attrs = m.group(1)
        hv = re.search(r"\[Http(Get|Post|Put|Delete|Patch)(?:\(([^)]*)\))?\]", attrs)
        if not hv:
            continue
        seg = (hv.group(2) or "").strip()
        if seg.startswith('"'):
            seg = seg.strip('"')
        elif seg:
            seg = consts.get(seg, "?" + seg)
        route = (base + "/" + seg).rstrip("/") if seg else base
        own = re.search(r"\[(Authorize[^\]]*|AllowAnonymous)\]", attrs)
        acc = access(own.group(1)) if own else cls_access
        summary = re.search(r'Summary\s*=\s*"([^"]*)"', attrs)
        actions.append((hv.group(1).upper(), route, m.group(2), acc, summary.group(1) if summary else ""))
    name = os.path.basename(path)[:-len("Controller.cs")]
    return name, base, actions


def render(controllers):
    total = sum(len(a) for _n, _b, a in controllers)
    out = [BEGIN,
           "<!-- MAINT: generated %d endpoints across %d controllers. Do not edit by hand. -->"
           % (total, len(controllers))]
    out.append('<h2 id="summary">Controllers at a glance</h2>')
    out.append('<div class="table-wrap"><table class="tight"><thead><tr><th>Controller</th>'
               '<th>Base route</th><th class="num">Actions</th><th>Access mix</th></tr></thead><tbody>')
    for name, base, actions in controllers:
        mix = sorted({a[3] for a in actions})
        out.append('<tr><td><a href="#ep-%s">%sController</a></td><td><code>api/v1/%s</code></td>'
                   '<td class="num">%d</td><td>%s</td></tr>'
                   % (base, name, base, len(actions), ", ".join(mix)))
    out.append('<tr><td><strong>Total</strong></td><td></td><td class="num"><strong>%d</strong></td>'
               '<td></td></tr>' % total)
    out.append("</tbody></table></div>")
    out.append('<h2 id="catalog">Endpoint catalog</h2>')
    badge = {"facility": "b-fac", "clinician": "b-clin", "anonymous": "b-anon", "any signed-in": "b-auth", "?": "b-open"}
    for name, base, actions in controllers:
        out.append('<h3 id="ep-%s">%s <span class="muted small">&#8212; <code>api/v1/%s</code></span></h3>'
                   % (base, name, base))
        out.append('<div class="table-wrap"><table class="tight"><thead><tr><th>Verb</th><th>Route</th>'
                   '<th>Action</th><th>Access</th><th>Purpose</th></tr></thead><tbody>')
        for verb, route, act, acc, summ in actions:
            out.append('<tr><td><span class="badge %s">%s</span></td><td><code>%s</code></td>'
                       '<td><code>%s</code></td><td><span class="badge %s">%s</span></td><td>%s</td></tr>'
                       % (VERB_BADGE[verb], verb, html.escape(route), act, badge[acc], acc,
                          html.escape(summ, quote=False)))
        out.append("</tbody></table></div>")
    out.append(END)
    return "\n".join(out), total


def main():
    files = sorted(glob.glob(os.path.join(CONTROLLERS, "*Controller.cs")))
    if not files:
        print("no controllers found under %s" % CONTROLLERS)
        return 1
    controllers = [parse(f) for f in files]
    block, total = render(controllers)
    for name, base, actions in controllers:
        print("  %-22s %-22s %3d" % (name, base, len(actions)))
    print("  %d endpoints across %d controllers" % (total, len(controllers)))
    bad = [a for _n, _b, acts in controllers for a in acts if a[3] == "?" or "?" in a[1]]
    for a in bad:
        print("  WARNING: could not resolve %s %s %s" % (a[0], a[1], a[2]))
    if "--write" in sys.argv:
        page = open(PAGE, encoding="utf-8").read()
        if BEGIN not in page or END not in page:
            print("markers not found in %s" % PAGE)
            return 1
        head, _, rest = page.partition(BEGIN)
        _, _, tail = rest.partition(END)
        with open(PAGE, "w", encoding="utf-8", newline="\r\n") as fh:
            fh.write(head + block + tail)
        print("  wrote %s" % os.path.relpath(PAGE, SRC))
    return 1 if bad else 0


if __name__ == "__main__":
    sys.exit(main())
