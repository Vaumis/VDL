# Interactive console and workspace UI

The CLI launch now explicitly requests a new Windows console with a scoped Unicode child environment, no inherited handles and no diagnostic Job Object. Existing sessions are not killed when closing the launcher. An offline synthetic child verifies console attachment, working directory and environment scope. This is not a real provider readiness test.

The workspace has a fixed left navigation rail, matte dark and muted light themes, system high contrast fallback, accessible control labels and six explicit diagnostic stages. The progress bar describes completed workflow stages, not connection health or a duration estimate. A fixed project releases link opens the browser only; there is no automatic download or update. Signed update infrastructure is still pending. GUI visual, keyboard and DPI matrix remain required.
