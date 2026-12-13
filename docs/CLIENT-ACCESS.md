# Client discovery and access boundaries

The user-device report showed a missing Claude CLI before any network probe. The launcher checks the current PATH and the documented native Windows user bin for Claude. Missing files are reported without contacting a provider. The launcher does not install clients automatically. A file being found does not authenticate its publisher. See https://support.claude.com/en/articles/14554922-claude-code-user-faq and https://code.claude.com/docs/en/cli-reference for official installation and auth status documentation.

HTTP 403 is an access denial of unknown cause; it is not evidence of nationality, location, or a suspended account. HTTP 429 is an endpoint rate limit, not necessarily a model quota. HTTP 451 is an access restriction. These responses stop the launcher check without automatic retry, identity changes, alternate routes or bypass attempts. A successful local authentication check does not imply account entitlement. No provider secrets or model prompts are used in automated tests.

Use the official clients only where authorized, and respect applicable provider access policies:
- https://help.openai.com/en/articles/7947663-chatgpt-and-openai-api-supported-countries-and-territories
- https://www.anthropic.com/legal/supported-regions

For users without access to a hosted service, a future independent local-model workspace may offer offline development without connecting to restricted providers. This is a separate potential feature, not currently implemented.

2.4.2 preview: official client setup links are available from the UI; the launcher never runs an installer. Claude auth status is parsed conservatively using documented JSON authMethod values and exit codes. Missing, invalid, timed-out, truncated, contradictory or unknown status does not authorize a one-click launch. Raw account fields are not shown or persisted by the launcher. No real Claude installation or authenticated service test has been performed. The official command is documented at https://code.claude.com/docs/en/cli-reference .
