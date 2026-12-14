# CLI executable selection

A shell command by bare name can pick a same-named executable from a workspace. The launcher must resolve an absolute local path for each official tool before diagnostics or launch. Explicit PATH entries remain trust inputs: this guard does not validate publisher signatures, prevent malicious PATH entries, junctions or changes to a file after resolution. Prefer the installed official clients. No network or provider authentication is involved in this test suite.

The core rejects relative paths, the current directory and project directory tree, unexpected file names, and unsafe batch paths. Only fixed diagnostic arguments are accepted. Native EXEs are launched without a shell; Windows npm CMD shims use the absolute Windows shell with AutoRun and delayed expansion disabled. Offline tests execute a synthetic shim, not any installed CLI.

UI integration must preserve the tested path, invalidate on project changes, and fail closed if no safe executable is found. Full source import and Windows integration remain separate release gates.
