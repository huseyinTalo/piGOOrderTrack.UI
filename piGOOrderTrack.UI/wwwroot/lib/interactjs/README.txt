This sandboxed environment has no internet access, so interact.js could not be vendored automatically.

Before deploying, download interact.js (UMD/minified, pinned version, e.g. 1.10.27) and place it at:
  wwwroot/lib/interactjs/interact.min.js

Source: https://interactjs.io/  or  https://www.jsdelivr.com/package/npm/interactjs
  File to download: dist/interact.min.js

The FloorPlan Edit view (Views/FloorPlan/Index.cshtml) references this path with a local
<script src="~/lib/interactjs/interact.min.js"></script> tag — no CDN is used at runtime,
per CLAUDE.md §2/§11 ("self-hosted, not CDN").
