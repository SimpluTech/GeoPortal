# GeoPortal interactive knowledge base

Open [index.html](index.html) from a complete checkout. The dashboard, diagrams, search and explorers work from a local file with JavaScript enabled. Node, a server and an internet connection are unnecessary for reading. GitHub links are external. File links point into the checkout and may open or download according to your browser.

From WSL2, run this from the repository root to open the file in the Windows default browser.

```bash
cmd.exe /C start "" "$(wslpath -w "$PWD/docs/interactive/index.html")"
```

If WSL interop or the file association is unavailable, run `explorer.exe "$(wslpath -w "$PWD/docs/interactive")"` and double-click `index.html`. You can also paste the path printed by `wslpath -w "$PWD/docs/interactive/index.html"` into Windows File Explorer.

Use Tab to navigate, Enter or Space on diagram nodes and the theme selector to choose light, dark or system. Wide diagrams scroll within their own area. Search result links open the matching detail. The API explorer only displays examples.

## Maintain the knowledge base

Source code and Markdown are authoritative. Update [architecture.json](architecture.json) with verified facts and source references. Keep published IDs stable across title or layout changes. Diagram edges point from requester to dependency or from parent to child as labelled. Use synthetic examples. Label concepts, proposals and incomplete milestones explicitly. Record the evidence date and distinguish local results from hosted CI. Keep suite coverage separate.

Regenerate the browser copy from the repository root with the available Node runtime. The commands use Node built-ins and require no npm dependencies.

```bash
node docs/interactive/sync-data.mjs --write
node docs/interactive/sync-data.mjs --check
node --check docs/interactive/app.js
```

The check compares the generated file byte-for-byte and validates references, graphs, ADR excerpts and the solution dependency inventory against source. Never edit `architecture.data.js` by hand. Afterwards open the page via `file://`, exercise changed links and details, and check the console in a desktop and narrow viewport. When reviewing a release, update the baseline only from verified build, test, audit and release records.

The generated data includes excerpts of the accepted ADRs. The validation command detects drift. Keep links to the full ADRs and use their Markdown when changing or superseding a decision. Code examples are illustrative. The debugging section records suggested breakpoints and future scope.
