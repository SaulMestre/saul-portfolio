# Verification Quickstart

1. Restore actual package-manager-generated locks and run the existing
   formatter, lint, typecheck, unit/coverage, build and backend tests.
   Run the existing engineering and secret scanning jobs unchanged in
   required context names and coverage thresholds.
2. Start the existing API and web using documented environment configuration.
   Confirm health, both HTTP reads, both locales, unknown/draft IDs, invalid
   arguments and throttling. Compare public DTOs with MCP results.
3. Connect MCP Inspector or a pinned SDK protocol client to /mcp. Check
   negotiation, tools/list, tools/call, resources/list/read, metadata, MIME
   type and text fallback. Run protocol tests from a clean build.
4. In a reference MCP Apps host, load the actual built resource and select
   project details. Verify bridge call, returned content, keyboard, themes,
   narrow widths and recoverable error. Exercise empty and invalid payload
   fixtures; never publish fixtures.
5. Verify backend publish contains the UI resource and works without a Node
   runtime. Compare home performance against existing lab thresholds, noindex
   and production showcase denial. Record actual test/coverage/artifact IDs.
6. After owner approves HTTPS test deployment, connect the actual endpoint
   in ChatGPT and Claude using their custom MCP connection flows. Record host
   and date, tool discovery, list, interaction, fallback and errors for each.
   Do not claim compatibility or directory availability until verified.

No local or real-host test execution is claimed by this design.
