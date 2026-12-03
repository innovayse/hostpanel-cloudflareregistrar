# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.4.0] - 2026-12-03

### Changed

- The plugin is built on `Hostpanel.Sdk` 3.19.0, pinned to exactly that version. `plugin.json` names it with
  `sdkPackageVersion`, and `minHostVersion` is now 0.12.0, the first host that ships it. Tests pin both.
- The phone number of a registrant is the structured `RegistrarContact.PhoneNumber` of the host, written in the
  documented `+{code}.{number}` form, when the host sends it; the free text number is read only when it is missing.

### Notes

- Renewal still answers not supported. SDK 3.19.0 has no way for a registrar to say that it renews a domain itself, so
  the host renewal job cannot be told to read the expiry instead of calling renew. The same holds for shared helpers
  for domain names, host names, status ranges and contact validation: 3.19.0 has none beyond `PluginHttp`, which the
  plugin already uses, so the local copies stay.
- There is no price list. The Registrar API has no call that lists the extensions it sells or their prices; a price
  appears only in the check of a named domain, so a list could only come from names written by hand.
- A zone is not created before a transfer in. Cloudflare asks for a zone that is already active, which needs the name
  servers of the domain changed at the current registrar; a zone made by the plugin would be pending and could not
  pass the check. The transfer check already refuses `zone_not_found`, `zone_status_invalid` and `invalid_zone_plan`.

## [1.3.2] - 2026-11-25

### Fixed

- `minHostVersion` is now 0.10.0, the first host that ships `Hostpanel.Sdk` 3.11.0, so the marketplace accepts the
  package and an older host is not offered a plugin it cannot load.

## [1.3.1] - 2026-11-25

### Changed

- The listing icon is now the brand's official square app icon instead of a wide wordmark, so it stays readable at
  small sizes and on dark backgrounds.

## [1.3.0] - 2026-11-21

### Added

- The plugin lists the domains the account holds (`IRegistrarDomainListPlugin`, capability `registrarDomainList`), one
  page of Cloudflare's cursor paging per call, so the host can import them. The connection test still reads only the
  envelope of the first page, so one registration with a status the documentation does not list cannot fail a valid
  token.
- The plugin suggests domain names (`IRegistrarSuggestionsPlugin`, capability `registrarSuggestions`) from the search of
  the Registrar API. Only names that can be registered at the standard tier are offered. It is not offered in test
  mode.
- The plugin reads the DNSSEC of a zone and switches it off (`IRegistrarDnssecPlugin`, capability `registrarDnssec`).
  Cloudflare makes the signing key and publishes the delegation signer record itself, so switching DNSSEC on, or
  setting a record the host made, is not supported. The plugin reads the record Cloudflare publishes and answers an
  empty list by switching DNSSEC off.
- The availability check says why a name is not available (registered or premium) and gives the price of a premium name
  when Cloudflare returns it.
- DNS records carry the proxy flag and the comment in both directions, and CAA records are supported. A proxied record
  must be an A, AAAA or CNAME record with the automatic time to live, and is refused before anything is sent otherwise.

### Changed

- An order that carries registry attributes, which the plugin cannot send because the documentation does not describe
  the values, is refused with `TldNotSupported` before anything is bought, on a registration and on a transfer. Nothing
  is dropped silently.
- `minHostVersion` is now 0.9.0, the first host whose capability table knows `registrarDomainList`,
  `registrarDnssec` and `registrarSuggestions`.

### Notes

- The administrative, technical and billing contacts, the term of a transfer and the acceptance of the terms are not
  sent, because the Registrar API has no member for them. The README says so and tests pin it.
- Child name servers, restoring a domain and a balance are not offered: the Registrar API has no call for them.

## [1.2.0] - 2026-11-21

### Changed

- The plugin is built on `Hostpanel.Sdk` 3.11.0, pinned to exactly that version. The settings in `plugin.json` now
  declare their `connectionRole`: `api_username` is the account name, `api_key` the API key and `test_mode` the test
  mode, so the host builds the connection from the saved settings by role and not by the name of the setting. A test
  pins the roles. `minHostVersion` is unchanged: the roles only add information, so the plugin keeps loading on
  every host it loaded on before.

## [1.1.0] - 2026-11-20

### Added

- The plugin reports its status to the Integrations page through the SDK's `IPluginStatus`. The status is the existing
  connection test over the saved settings: healthy when Cloudflare accepts the token, unavailable with a fixed sentence
  when nothing usable is saved, when the token is refused or when Cloudflare cannot be reached. The sentence never
  holds the token or a word of Cloudflare. The settings are read in one place, `CloudflareSettings`.

### Changed

- The plugin is built on `Hostpanel.Sdk` 3.10.0, pinned to exactly that version, which moves the pin from 3.7.0. The
  releases in between add optional members and types only, so no code of the plugin changed because of it.
- The README says that `"sdkVersion": "1.0"` in `plugin.json` is the plugin contract level, the one value the host
  accepts, and not the package version.
- The README says why there is no price list: the documentation publishes no list of the extensions the API sells, so
  the prices of a domain check could only be probed from a list written by hand.

## [1.0.1] - 2026-11-12

### Changed

- The plugin is built on `Hostpanel.Sdk` 3.7.0, pinned to exactly that version.
- The mask printed in place of a secret is the SDK's `SecretMask.Text`; the local `CloudflareMask` is removed.
- The bounded send, the bounded read of the body, the deadline and the check of the final host are the SDK's
  `PluginHttp`. The hand written copies in `CloudflareHttp` are removed, and a fault of `PluginHttp` is mapped to the
  plugin's own `CloudflareUnavailableException` in one place. The deadline now bounds the send and the read of the body
  each, not the two together. A test runs `PluginHttpContract.AssertRedirectIsNotFollowedAsync`.
- An answer with a success status but no `success` member is now treated as unexpected and thrown, as one with
  `success` false already was, because Cloudflare always sends the member.
- The README documents the `PLUGIN_RUNS_ON` repository variable and says the self hosted runner serves only this
  private repository. The checks that need a real Cloudflare account stay as release checks in the README.

## [1.0.0] - 2026-11-12

### Added

- First release: the Cloudflare Registrar plugin for Hostpanel, built on `Hostpanel.Sdk` 3.6.0. It checks whether a
  name can be registered, registers a domain, starts a transfer in after a read only eligibility check, reads the state
  of a registration for the host to poll, switches the automatic renewal, and lists, adds, changes and removes DNS
  records through the zone API.
- Only calls that Cloudflare documents are made. Renewal, the authorization code, the contact, the name servers, the
  registrar lock, WHOIS privacy and the price list have no call in the Registrar API, so they answer not supported,
  after a read that still tells a domain the account does not hold. A lock or a privacy that is already as wanted is
  answered as applied.
- A refusal is placed only from what the documentation lists: the reasons of a domain check and of a transfer check,
  and the HTTP status together with the numeric code of Cloudflare's envelope, in one fixed table (401 and 403 for a
  rejected token, 404 for a domain, a workflow or an extension the account does not hold, and the codes 1006, 1007 and
  1008 of the domain check). The message of an error is never read. A body that is not the envelope of a failed call
  is not a refusal, and a success status with `success` false is not trusted. Anything else, including the failure of
  a registration workflow, whose reason is not documented, throws, so the host retries after it has read the state
  again.
- A registration, a transfer and an update send `Prefer: respond-async`, and a repeat after a lost or timed out answer
  reads the status of the workflow (`registration-status`, `transfer-in-status`, `update-status`), so the earlier
  order is found and nothing is bought twice.
- The removal of a DNS record counts only when the answer carries the identifier of the record that was sent.
- A transfer of a name below `.uk` needs no authorization code and sends none.
- An extension whose registration schema asks for contact values or acknowledgements that the plugin does not send is
  refused as not supported before anything is bought.
- The endpoint is fixed to `api.cloudflare.com` on port 443. The API token goes in the authorization header only. The
  test mode selects the Registrar sandbox on the same host; the zone API and the transfer have no sandbox, so those
  answer not supported in test mode and nothing is sent.
- Every answer is read with a cap of 4 MiB (the announced length and the bytes read), under a deadline of 30 seconds on
  the plugin's `TimeProvider`, and an answer that did not come from the host, scheme and port of the API is not trusted.
  A transport failure, also one that breaks off the body, leaves without its cause.
- The icon, cover and screenshots use the official Cloudflare logo, unchanged.
