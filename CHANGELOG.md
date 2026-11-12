# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.0.0] - 2026-11-12

### Added

- First release: the Cloudflare Registrar plugin for Hostpanel, built on `Hostpanel.Sdk` 3.6.0. It checks whether a
  name can be registered, registers a domain, starts a transfer in after a read only eligibility check, reads the state
  of a registration for the host to poll, switches the automatic renewal, and lists, adds, changes and removes DNS
  records through the zone API.
- Only calls that Cloudflare documents are made. Renewal, the authorization code, the contact, the name servers, the
  registrar lock, WHOIS privacy and the price list have no call in the Registrar API, so they answer not supported, after
  a read that still tells a domain the account does not hold. A lock or a privacy that is already as wanted is answered
  as applied.
- A refusal is placed only from the reasons the documentation lists: the reasons of a domain check and of a transfer
  check, and 401 and 403 for a rejected token. A 404 on the read of one registration means the account does not hold it.
  Anything else, including the failure of a registration workflow, whose reason is not documented, throws, so the host
  retries after it has read the state again.
- The endpoint is fixed to `api.cloudflare.com` on port 443. The API token goes in the authorization header only. The
  test mode selects the Registrar sandbox on the same host; the zone API and the transfer have no sandbox, so those
  answer not supported in test mode and nothing is sent.
- Every answer is read with a cap of 4 MiB (the announced length and the bytes read), under a deadline of 30 seconds on
  the plugin's `TimeProvider`, and an answer that did not come from the host, scheme and port of the API is not trusted.
  A transport failure, also one that breaks off the body, leaves without its cause.
- The icon, cover and screenshots use the official Cloudflare logo, unchanged.
