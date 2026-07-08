This sandboxed environment has no internet access, so Chart.js could not be vendored here automatically.

Before deploying, download Chart.js (UMD build, pinned version, e.g. 4.4.4) and place it at:
  wwwroot/lib/chartjs/chart.umd.min.js

Source: https://www.jsdelivr.com/package/npm/chart.js (file: dist/chart.umd.min.js)

The Dashboard view (Views/Dashboard/Index.cshtml) references this path with a local
<script src="~/lib/chartjs/chart.umd.min.js"></script> tag — no CDN is used at runtime,
per CLAUDE.md §2/§11 ("self-hosted, not CDN").
