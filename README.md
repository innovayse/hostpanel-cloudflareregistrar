# Hostpanel Cloudflare Registrar plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/)

A domain registrar plugin for [Hostpanel](https://github.com/innovayse/hostpanel) that works with domains held at
[Cloudflare Registrar](https://developers.cloudflare.com/registrar/). Owned and published by Innovayse. It is an
external plugin: a separate .NET class library that references only the published `Hostpanel.Sdk` package and
implements `IRegistrarOperationsPlugin`.

- Plugin id: `cloudflareregistrar`, type `Registrar`, capabilities `registrarOperations`, `registrarDomainList`,
  `registrarDnssec` and `registrarSuggestions`, manifest version 2. It needs Hostpanel 0.12.0 or later, the
  first host that ships SDK 3.19.0, which the plugin is built on and which `sdkPackageVersion` in `plugin.json` names.
- SDK: `Hostpanel.Sdk` **3.19.0** from nuget.org, pinned in `Directory.Packages.props`. The manifest declares
  `"sdkVersion": "1.0"`, the plugin contract level the host accepts (exactly that value), which is not the package
  version.
- Target: `net8.0`.
- License: proprietary, all rights reserved by Innovayse (see `LICENSE`).

## What it does

One plugin instance serves one Cloudflare account, which arrives with each call as the `RegistrarConnection` the admin
saved. The plugin keeps no state between calls. The reference of a domain is its name, in lower case, the same on the
first call and on every repeat. The calls are the ones of the
[Registrar API](https://developers.cloudflare.com/api/resources/registrar/) and of the zone API
([DNS records](https://developers.cloudflare.com/api/resources/dns/subresources/records/)); nothing else is called.

| Operation | How |
|---|---|
| Check availability | `POST /accounts/{account_id}/registrar/domain-check`. A name is available when the check says it is registrable at the standard tier. A name that is taken, or premium priced (which the API does not register), is not available, and the answer says why (`Registered` or `Premium`); for a premium name it also carries the price that the check gives, in the currency Cloudflare names. An extension the API does not sell is refused as `TldNotSupported`. |
| List the domains | `GET /accounts/{account_id}/registrar/registrations` with `per_page=50` and the `cursor` of the page wanted. The cursor is the one Cloudflare gives in `result_info.cursor`, passed to the host as it is and sent back unchanged; an empty one ends the list. A cursor that is empty or longer than 256 characters is refused as `Other` and never sent. Each registration is read with the same rules as a single one, so the name is the reference. |
| Domain suggestions | `GET /accounts/{account_id}/registrar/domain-search` with `q` and `limit`. Only names that Cloudflare says are registrable at the standard tier are offered, and only in the extensions the host asked for (applied to the names Cloudflare returns for the limit, so fewer can come back) when it named any. The search answers from cached data, so the registration runs its own check. In test mode it is `NotSupported` and nothing is sent. |
| DNSSEC | `GET` and `PATCH /zones/{zone_id}/dnssec`. See below. |
| Register | Reads `GET /accounts/{account_id}/registrar/registrations/{domain}` first: a domain the account holds is `AlreadyApplied` with its reference and nothing is bought. A domain that is not shown yet is looked up in `GET /accounts/{account_id}/registrar/registrations/{domain}/registration-status`: a workflow that is still going is `AlreadyApplied` too and keeps the host polling. Then the domain check, then `GET /accounts/{account_id}/registrar/extensions/{extension}` (see below), then `POST /accounts/{account_id}/registrar/registrations` with `Prefer: respond-async`. A workflow that finished is answered with its expiry; one that is still running keeps the host polling. |
| Transfer in | Reads the registration first, then `GET /accounts/{account_id}/registrar/registrations/{domain}/transfer-in-status` for a transfer that is still going, then asks `POST /accounts/{account_id}/registrar/domain-transfer-check`, which only reads, and starts `POST /accounts/{account_id}/registrar/registrations/{domain}/transfer-in` with `Prefer: respond-async` only when the check allows it. The answer keeps the host polling. A name below `.uk` has no authorization code: none is needed and none is sent. |
| Check an order | `GET /accounts/{account_id}/registrar/registrations/{domain}`. Active ends the polling, `registration_pending` and `transfer_pending` keep it going, and expired, suspended, redemption and pending delete are refused. |
| Auto renewal | `PATCH /accounts/{account_id}/registrar/registrations/{domain}` with `auto_renew` and `Prefer: respond-async`, after reading the registration and `GET /accounts/{account_id}/registrar/registrations/{domain}/update-status`. A state that is already as wanted is `AlreadyApplied`; an earlier update that is still going makes the call throw, so the host retries once it is over. |
| Registrar lock, WHOIS privacy, prepare an outgoing transfer | Read only: a registration already in the wanted state is `AlreadyApplied`, anything else is `NotSupported` (see below). |
| DNS records | The zone is found with `GET /zones?name=&account.id=`, then `GET`, `POST`, `PATCH` and `DELETE` on `/zones/{zone_id}/dns_records`. See below. |
| Test the connection | `GET /accounts/{account_id}/registrar/registrations?per_page=1`, the same read as the list. Connected, authentication failed (401 or 403), not configured (no account identifier or token saved) or unreachable. It makes up no version and no count. |
| Status on the Integrations page | `IPluginStatus`: the same read as the connection test, over the saved settings, shown as healthy or unavailable with a fixed sentence (not configured, token refused, unreachable). The detail never holds the token or a word of Cloudflare. |

All calls go through the host's `IPanelTransport`; the plugin never creates its own `HttpClient`.

### DNS records

Cloudflare gives every record an identifier, but the host keeps none, so a change reads the records of the type and name
it touches (the documented `type` and `name` filters of the list), finds the record by type, name and value, and acts on
the identifier Cloudflare returned. A record that is already there is `AlreadyApplied` on add, a record that is gone is
`AlreadyApplied` on delete, and an update whose result is already in the zone is `AlreadyApplied`. A change of type or
name is one `PATCH`. The proxy flag and the comment of a record are sent only when the host states them, so a change
never touches what the host did not name; the tags of a record are never sent. A record that already has the wanted
time to live, proxy flag and comment is `AlreadyApplied`, and one that differs only in the proxy flag or the comment is
changed. Only A, AAAA and CNAME records can be proxied, and a proxied record has the automatic time to live, so a
proxied record of another type, or with a time to live of its own, is refused as `DnsRecordInvalid` before anything is
sent. The proxy flag is not sent for the other types. The plugin sets no limit on the length of a comment; Cloudflare
applies its own.

Supported types are A, AAAA, CNAME, MX, TXT, NS and CAA. A CAA record is written to Cloudflare as its flags, tag and
value (the `data` object) and read back the same way. The host carries it as one text, the flags, the tag and the value
in quotes, for example `0 issue "ca.example"`; a text that does not have that form is refused as `DnsRecordInvalid`.
A service record keeps its port and weight in a data object, and the contract does not say how those are carried in
the value, so it is refused when written; it and the types the contract does not know are left out when the zone is
read. A time to live of zero stands for Cloudflare's automatic one (the API's value 1); otherwise it must be 60 to
86400 seconds. The text of a TXT record is written as one quoted character string
and read back from any number of them. A name in the contract is relative to the zone (`@` for the zone itself) and is
sent as the complete name. The zone is read page by page, 100 records at a time, up to 100 pages.

A change of a record counts only when the answer carries the identifier of the record that was sent: the record itself
for a change, and an object with only the `id` of the record for a removal. An answer about another record throws.

The zone API has no sandbox. In test mode every record operation is `NotSupported` and nothing is sent.

### DNSSEC

Cloudflare makes the signing key of a zone itself and publishes the delegation signer record for a domain it registers,
so the host cannot choose the records. The plugin reads and switches off, and nothing more:

- Reading answers the one record Cloudflare publishes (key tag, algorithm, digest type and digest) while the status is
  `active`, and no record in any other status.
- Setting the empty list switches DNSSEC off with `PATCH` and the status `disabled`. It is `AlreadyApplied` when the
  status is already `disabled` or `pending-disabled`, so a repeat after a lost answer changes nothing.
- Setting the record Cloudflare publishes now is `AlreadyApplied`. Any other list is `NotSupported`, and so is switching
  DNSSEC on: it stays in the Cloudflare dashboard or the zone API.
- It uses the zone API, which has no sandbox, so in test mode both operations are `NotSupported` and nothing is sent.

### Not offered

The plugin offers an operation only when Cloudflare's Registrar API has a call for it. These answer `NotSupported`, and
for a domain the account does not hold they answer `NotFound` first, because the registration is read before the
answer:

- **Renewal.** The Registrar API has no renewal call; the guide lists it among the functions "not yet available through
  the API". A registration renews itself when its automatic renewal is on (Cloudflare starts about 30 days before the
  expiry), and the dashboard renews it by hand. So the host's renewal is `NotSupported`; use the automatic renewal.
- **Authorization code (EPP).** No call returns it.
- **Contact.** No call reads the contact of a registration, and the guide lists contact updates among the functions not
  yet available. A registration is made with the contact the host sends, as the registrant.
- **Name servers.** Every domain at Cloudflare Registrar uses the name servers Cloudflare assigns to its zone
  ([FAQ](https://developers.cloudflare.com/registrar/faq/)), and the API has no call to change them. The name servers
  the host sends with a registration are not sent.
- **Lock and WHOIS privacy.** The update call accepts `auto_renew` only ("This endpoint currently supports updating
  `auto_renew` only"). The registration shows both, so a registration already in the wanted state is `AlreadyApplied`;
  the privacy is chosen with the registration or the transfer (`privacy_mode`).
- **Cancel a transfer in.** No call cancels one.
- **The price list of the extensions.** The API gives the price of one name at a time, in a domain check; it has no list
  of the extensions with prices, and the documentation publishes no list of the extensions the API sells, so a list
  could only be probed from a list written by hand. The plugin keeps none.
- **Transfers in and DNS in test mode.** The sandbox paths of the schema have no transfer and the zone API has no
  sandbox, so both answer `NotSupported` in test mode and send nothing.
- **Child name servers, restoring a domain from redemption, and a balance.** The Registrar API has no call for any of
  them, and Cloudflare bills a card on the account, so there is no prepaid balance.
- The optional interfaces for e-mail forwarding, the DNS management switch, the WHOIS lookup, child name servers,
  restore and the balance are not implemented and the manifest does not declare their capabilities. Cloudflare
  Registrar has no forwarding or WHOIS call, and a zone cannot be switched off for a registered domain.

What the host sends with an order and the plugin does not use, and why that is safe:

- **Administrative, technical and billing contacts.** The registration call takes the registrant from a caller; the
  documentation says every extension it supports needs only that. The three other roles are not sent, and the
  registrant is the contact at the registry.
- **The term of a transfer.** The transfer call has no term, so the period of the host is not sent.
- **The acceptance of the terms.** Cloudflare records no consent through the API, so the acceptance the host may send
  with an order is not used.
- **Registry attributes** are the exception: they are never dropped. See below.

Premium domains are not registered: the API does not support them and says so in the check.

### Extensions the plugin cannot register

The registration schema of an extension
(`GET /accounts/{account_id}/registrar/extensions/{extension}`, member `registration_schema`) says what a
registration on it has to carry. The plugin sends the domain name, the term, the two options and the registrant. When
the schema defines `contact_extensions` (the registry specific contact values, for example the nexus fields of `.us`,
the registrant type of `.uk` or the legal type of `.ca`) or `acknowledgements`, the plugin cannot make the
registration complete, so it refuses with `TldNotSupported` before it buys anything, instead of sending a request that
Cloudflare would answer with a 4XX again and again. The extension asked about is everything after the first label of
the name (`com` for `example.com`, `co.uk` for `example.co.uk`); an extension Cloudflare does not know is refused
the same way. Which extensions that excludes is Cloudflare's to say and can change; read the schema of an extension
with the call above to see it. The plugin reads it on every registration and keeps no list of its own.

The registration call does take `contact_extensions` and `acknowledgements`, as maps whose keys come from that schema.
The documentation does not describe the value types, and no real schema has been recorded, so the plugin sends neither.
An order that carries registry attributes (the host's extended attributes) is therefore refused with `TldNotSupported`
before anything is bought, on a registration and on a transfer alike, and is never placed with the attributes dropped,
which would give the registry wrong or missing data. When the schema has been recorded for an extension, sending the
attributes can be added.

### Refusals and the answers that throw

A refusal is an outcome, and it is placed only from what the documentation gives for it:

- The reasons of a domain check: `domain_unavailable` and `domain_premium` are `DomainUnavailable` (and a name that is
  not available for the availability check); `extension_not_supported_via_api`, `extension_not_supported` and
  `extension_disallows_registration` are `TldNotSupported`.
- The reasons of the transfer check: `invalid_auth_code` and `invalid_auth_code_format` are `EppCodeInvalid`;
  `extension_not_supported_via_api` and `extension_not_supported` are `TldNotSupported`; every other documented reason
  (`domain_locked`, `domain_premium`, `extension_disallows_transfer`, `domain_not_exists`, `domain_on_cloudflare`,
  `registry_status`, `domain_outside_transfer_window`, `domain_max_term`, `dnssec_enabled`, `zone_not_found`,
  `zone_status_invalid`, `invalid_zone_plan`, `domain_unsupported`) is `TransferNotAllowed`. When several apply the code
  comes first, then the extension.
- The status 401 or 403 is `AccessDenied`. A 404 on the read of one registration, of the status of a workflow or of
  an extension means the account does not hold it. The documented codes 1006, 1007 and 1008 of a 400 on the domain
  check mean the check rejected the name, which is `TldNotSupported`.
- An extension whose registration schema asks for registry specific contact values (`contact_extensions`) or for
  acknowledgements (`acknowledgements`), which the plugin does not send, is `TldNotSupported`, before anything is
  bought. An order that carries registry attributes is refused the same way. See "Extensions the plugin cannot
  register".
- Input the documentation rules out is refused before anything is sent: a period outside 1 to 10 years, a contact
  without a street, a city, a state, a postal code, a two letter country, or a phone number of the form
  `+{code}.{number}`, a DNS record of a type or with a time to live the plugin cannot write, a proxied record that
  cannot be proxied, a CAA value that is not flags, tag and value, and a list cursor that cannot be one.

A refusal is placed from the HTTP status and the numeric error code of Cloudflare's envelope (`success`, `errors`,
`messages`, `result`), in one fixed table, and only when the body really is the envelope of a failed call: `success`
is false and at least one error has an integer `code`. The message of an error is never read, logged or used for a
decision. The table holds 401 and 403 (any code), 404 (any code, on the reads that can tell) and 400 with the codes
1006, 1007 and 1008. A 404 whose body is not such an envelope, such as the page of a gateway, is not the absence of a
domain. A success status with `success` false is not trusted either.

Everything else throws a `CloudflareUnavailableException` whose `Kind` is one of `RateLimited` (429), `ServerError`
(5xx), `Unreachable`, `TimedOut`, `TooLarge`, `RedirectedAway` or `Unexpected`. `Unexpected` covers an answer that is
not what the documentation describes, a success status the API does not give for the call, a word that is not on the
documented list, and a refusal that is not one of the above: any other status of a refused call, and a workflow that
failed, because the documentation does not list the reasons of a failed workflow. So a purchase is never reported as
refused on a guess, and the host retries after it has read the state again. The message names the operation, the kind
and the status, never the body or the cause of a transport failure. The plugin never retries by itself.

An unasked cancellation, such as the timeout of the host's own transport, is a `TimedOut`; a cancellation by the caller
is passed on.

## How a repeat stays safe

- **State first.** Every change reads what the account holds before it sends anything, so a retry after a lost answer
  finds the work done. A registration or a transfer looks at the account before it orders.
- **The status of the workflow too.** A registration may not show in the account while its workflow is running, so a
  registration, a transfer or an update that finds nothing reads the status of its workflow
  (`registration-status`, `transfer-in-status`, `update-status`). A workflow that is still going (pending, in
  progress, action required or blocked) is the earlier attempt: nothing is ordered twice. One that succeeded or failed
  does not stop a new order.
- **A workflow is not waited for.** Registrations, transfers and updates are workflows at Cloudflare, and the calls
  that start them send `Prefer: respond-async`, so the connection is not held past the deadline of 30 seconds and the
  answer is not lost to it. A registration or a transfer that is still running keeps the host polling with
  `CheckDomainActive`; an update that has not succeeded throws, and the retry reads the state again.
- **Bounded reads.** A whole call runs under one deadline of 30 seconds on the plugin's `TimeProvider`, and an answer
  longer than 4 MiB, announced by its length or found while reading, is not read to the end. An answer that did not come
  from the host, scheme and port of the API (a redirect the transport followed) is not trusted, and a connection that
  breaks off while the body is read is an unreachable Cloudflare.
- **Exact words.** Status words, workflow states, reasons and record types are matched by exact name against fixed
  tables; nothing is parsed into an enum.

## Credentials and environments

The host builds the `RegistrarConnection` from the saved settings by the `connectionRole` each setting declares in
`plugin.json` (SDK 3.19.0), whatever the setting is called:

- `api_username` (role `accountName`) sets the connection member `AccountName`: the identifier of the Cloudflare
  account (letters and digits, at most 32 characters).
- `api_key` (role `apiKey`) sets the connection member `ApiKey`: a Cloudflare API token. Stored encrypted.
- `test_mode` (role `testMode`) sets the connection member `TestMode`: use the Registrar sandbox.

The token goes in the `Authorization: Bearer` header and nowhere else; it is never in an address, a body, a log line, an
exception or a printed record. A token or an identifier with a character outside letters, digits, hyphen and
underscore (the identifier: letters and digits) is refused before anything is sent.

Create the token in the Cloudflare dashboard with the permissions the documentation names:

- the Registrar write permission on the account (the Registrar API guide asks for "an API token with Registrar write
  permissions"), for everything but the DNS records;
- for the DNS records, Zone read (for `GET /zones`) and DNS write (for the record calls), on the zones of the domains.

The endpoint is fixed to `https://api.cloudflare.com/client/v4/` on port 443. The saved address (`ApiUrl`) is not
used to build a call; it is accepted only when it is empty or names that host (plain https, default port, no user
information, query or fragment, and the path of the API or none), and anything else is refused (`AccessDenied`, or
`NotConfigured` for the connection test).

The live Registrar (`/accounts/{account_id}/registrar/`) and the sandbox
(`/accounts/{account_id}/registrar-sandbox/`) are told apart by the path alone.
`CloudflareConnection.TryCreate` picks the environment in one place: with the test mode on every call goes to the
sandbox, with it off to the live Registrar. The sandbox paths exist in the published OpenAPI schema; the guides do not
describe them.

## Assumptions to verify against Cloudflare

The tests run against a fake Cloudflare written from the published OpenAPI schema and the guides, not against the real
one. No call has been made to Cloudflare. What the schema and the guides state is not listed here. These are the points
that are still unverified. They are the release checks: run each against a real Cloudflare account, the sandbox where it
has the call, before the first release:

- The Registrar API is in beta. The guide lists transfers among the functions "not yet available through the API", while
  the API reference documents `transfer-in`, `transfer-in-status` and `domain-transfer-check`. The plugin follows the
  reference.
- The permission the Registrar calls need is named "Registrar write" in the guide; the page of the token permissions
  does not list it, so the exact name in the token form is unverified.
- The host reads the status of the plugin with `IPluginStatus.GetStatusAsync`, which carries no connection. The saved
  settings are in the plugin configuration under `integration:cloudflareregistrar:{key}`, and the plugin builds the
  connection from them as the host does for a call.
- The host maps `api_username` to the connection's account name, `api_key` to its API key and `test_mode` to its test
  mode, and passes no address.
- `GET /accounts/{account_id}/registrar/registrations/{domain}` answers a domain the account does not hold with a 404
  and the envelope of a failed call (the schema shows "Domain not found" with the code 10000 under its 4XX answer and
  names no status). The same holds for the three status reads and for the extension read. Every first registration
  depends on it.
- 401 and 403 are the answers to a token that is not accepted or not allowed, with an envelope of any integer code; the
  schema gives no status for it.
- The registration schema of an extension lists `contact_extensions` and `acknowledgements` among its `properties`
  or its `required` members when the extension needs them. The schema only says the member is a JSON Schema, so the
  exact shape is unverified.
- The list of registrations pages by `cursor`, and a 401 or 403 on it means the token is not accepted. The sandbox
  has the same list, which the connection test already relies on.
- The domain search is not in the sandbox, so the plugin does not send it there. Its answer holds `name`, `registrable`,
  `tier` and `pricing` for each name, as the Registrar guide shows; a name that is not registrable may lack `reason`.
- The `pricing` object of a domain check holds `currency`, `registration_cost` and `renewal_cost` as decimal texts. A
  premium name may lack it; the plugin then gives no price.
- `GET` and `PATCH /zones/{zone_id}/dnssec` work with the Registrar token for a zone of a registered domain, and the
  token needs the DNS write permission for the change. The `status` word after a switch off is `disabled` or
  `pending-disabled`.
- A CAA record is created with `data` (flags, tag, value) and without `content`, and Cloudflare returns the same `data`
  when it is read back. The documentation does not state a limit on the length of a comment.
- The status of a workflow answers 404 until the first workflow of that kind exists, and the status of the latest one
  afterwards; an old workflow that succeeded or failed is not the earlier attempt.
- The sandbox has the same calls and answers as the live Registrar for the calls it lists (domain check, list, create,
  read and update of a registration), and holds no transfer in.
- A succeeded registration workflow carries the finished registration in `context.registration`, as the guide's example
  shows, and the plugin reads the expiry from it. A workflow that is succeeded or failed has `completed` true, and the
  others false; the plugin refuses an answer where they disagree.
- A registration or a transfer shows in `GET /accounts/{account_id}/registrar/registrations/{domain}` as soon as it is
  accepted, so the check on an order does not answer not found for a domain that was just ordered.
- `GET /zones?name=&account.id=` returns the zone of an exact name, and the records filters `type` and `name` are exact
  matches (the schema calls `name` an alias of `name.exact`).
- Cloudflare returns the text of a TXT record as quoted character strings, as the schema says it must be written, and a
  `PATCH` of a record may change its type and name.
- The contact phone is accepted in the form the host gives it only when it has the documented `+{code}.{number}` form;
  the plugin refuses any other before sending. When the host sends the structured number
  (`RegistrarContact.PhoneNumber`, SDK 3.19.0) it is written with `ToEpp()`, which is that form, and the free text is
  not read.

## Development

```bash
dotnet build -p:NuGetAudit=false
dotnet test --no-build
```

The marketplace pictures in `screenshots/` are rendered from the SVG sources in `design/`.

### Runners

The workflows read the repository variable `PLUGIN_RUNS_ON`, a JSON value that names the runner of every job, for
example `"self-hosted"` or `["self-hosted", "linux"]`. When it is not set the jobs run on `"ubuntu-latest"`. The self
hosted runner serves only this private repository. That is what keeps the note in `ci.yml` true that the CI workflow,
which has no secrets, is safe to run on pull requests from forks: the repository is private, so no outside fork can open
a pull request that runs on it. Do not attach the runner to a public repository.

Read `rules/` before changing anything. Releases are described in `rules/plugin.md`.

## Brand assets

The Cloudflare name and logo belong to their owner and are used here only to identify the integration. The logo is the
colour logo that the Cloudflare press kit page (https://www.cloudflare.com/press-kit/) shows in its header, the file
https://cf-assets.www.cloudflare.com/dzlvafdwdttg/69wNwfiY5mFmgpd9eQFW6j/d5131c08085a977aa70f19e7aada3fa9/1pixel-down__1_.svg
(the press kit download itself holds raster images only):

- `src/Innovayse.Hostpanel.Plugins.CloudflareRegistrar/assets/icon.png` is the plugin icon: the official square
  Cloudflare app icon (the favicon of cloudflare.com), scaled to 128 by 128 pixels. It is a square, so it stays readable
  at small sizes and on dark backgrounds.
- `design/cloudflare-logo.svg` is the logo file above, complete, with only `role="img"` and a `<title>` added.
- The cover and the screenshots embed that logo unchanged on a light ground, with clear space around it. Their drawings
  are made-up interface sketches with made-up data.

## License

Copyright (c) 2026 Innovayse. All rights reserved. See `LICENSE`.
