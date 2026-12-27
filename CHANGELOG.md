# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [0.1.0] - 2026-12-27

### Added

- `RdapClient` with lookups for domains, name servers, entities, IP networks
  (address or CIDR prefix) and autonomous system numbers.
- IANA bootstrap (RFC 9224) for DNS, IPv4, IPv6, ASN and object tags:
  longest-match server selection, HTTPS preferred, in-memory cache with
  `Cache-Control`/`Expires` lifetime, ETag/Last-Modified revalidation, stale
  fallback when a refresh fails, and an optional `FileBootstrapStore`.
- Typed models (RFC 9083) including events, notices, links, secure DNS,
  `cidr0` CIDRs and a lenient jCard (RFC 7095) reader for entity contacts.
- Redirect handling (RFC 7480) with a limit and HTTPS-to-HTTP protection,
  `429 Too Many Requests` retries honouring `Retry-After`, per-request
  timeouts, response size limit and IDN (punycode) domain names.
- System.Text.Json source generation, so the library is trimming and Native AOT
  compatible.
- `rdap` command-line tool (`RdapDotnet.Tool`, a .NET global tool):
  `domain`, `nameserver`, `ip`, `asn` and `entity` commands, query type
  guessing, readable summaries or `--json`, on-disk bootstrap cache, distinct
  exit codes. The tool also publishes as a Native AOT binary.
- Release workflow attaching the library and tool packages with SHA256SUMS
  to GitHub releases.

[Unreleased]: https://github.com/thanhan92f1/rdap-dotnet/compare/v0.1.0...HEAD
[0.1.0]: https://github.com/thanhan92f1/rdap-dotnet/releases/tag/v0.1.0
