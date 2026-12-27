# rdap-dotnet

A Registration Data Access Protocol (RDAP) client for .NET 8+ and an `rdap`
command-line tool.

> Status: under construction. The first release will be `v0.1.0`.

## Why

RDAP (RFC 9082, RFC 9083, bootstrap RFC 9224) is the JSON-over-HTTPS
replacement for WHOIS. Since January 2025 ICANN no longer requires gTLD
registries and registrars to run port-43 WHOIS, yet most .NET code still opens
a TCP socket to port 43 and scrapes free-form text. This project provides a
small, dependency-free, trimming/AOT-friendly RDAP client with IANA bootstrap,
typed models and sensible HTTP behaviour.

## License

MIT, see [LICENSE](LICENSE).
