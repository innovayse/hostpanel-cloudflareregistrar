# Testing

> **Required:** every member documented (tests included), every block braced, every change tested.
> [documentation.md](documentation.md) · [code-style.md](code-style.md)

A change is finished when its tests exist and pass. Tests are written with the code, in the same change.

## The test project

`tests/Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests` mirrors `src/`: `Domain/`, `Application/`,
`Infrastructure/`, plus `Architecture/` and `Support/` (fakes and the one helper that reads the repository). xUnit,
plain `Assert`.

| Folder | Tests | Against |
|---|---|---|
| `Domain/` | every rule and value type: names, the connection, status words, DNS matching | nothing, pure |
| `Application/` | the plugin through its public surface, including the `RegistrarContract` checks of the SDK | a fake Cloudflare behind a fake `IPanelTransport` |
| `Infrastructure/` | the HTTP layer and the client: header, address, limits, deadline, paths, bodies, the JSON setup, failure classification, what a failure reveals | a scripted message handler |
| `Architecture/` | the layer rules, and the house rules the compiler does not enforce, read from the source files | the compiled assembly and the sources |
| root | manifest, listing, release metadata and ownership | the files of the repository, through `Support/RepositoryFiles` |

Test names are `Method_Scenario_Expectation`. Every test class is `sealed` and every class and method carries an XML
summary. A test name that claims a specific failure must assert it.

## Rules

- **No network, ever.** Cloudflare is a fake `HttpMessageHandler` (`FakeCloudflareServer`) that keeps the state of a few
  domains and zones, checks the token, applies the changes it is sent and records every request.
- **No mocks of our own code.** Real classes run; only the outside (the HTTP handler, the transport, the clock) is
  replaced by a fake. A mocking library is not used.
- **The fake answers like Cloudflare.** An address the API lacks gets a 404 that is not the envelope (the page of a
  gateway), a missing domain, workflow or extension gets the envelope of a failed call with the code 10000, and the
  workflows started by a registration, a transfer or an update are kept for the status reads.
- **Idempotency is tested with the SDK's `RegistrarContract`** (repeats, reads that answer values, an unknown domain,
  the connection test, secrets in printed results), and with the lost-answer case: the fake applies a change and then
  drops the answer, and the retry must find the work done; and with the case of a workflow that is still going while
  the registration does not show yet.
- **Secrets never leak.** Tests assert that a token, an authorization code and the personal data of a contact do not
  appear in a request address, a log line, an exception message or a printed record.
- **Fixtures are synthetic.** No real host name, key or account data; addresses are from the documentation ranges.
- **Warning logs are asserted by content**: the operation, the status and the code are there, and nothing else is.
- **One helper reads the repository** (`Support/RepositoryFiles`): the root, the manifest and the header of a WebP
  image.
- **Markdown is wrapped at 120 characters too.** `Architecture/SourceRulesTests` reads the markdown files of the root
  and of `rules/`; only a table row and a line that is one address may be longer.

## Running

Run the build and the tests with the repository's `.editorconfig` in the build; warnings are errors:

```bash
dotnet build -p:NuGetAudit=false
dotnet test --no-build
```
