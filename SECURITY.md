# Security policy

## Supported versions

Only the latest released minor version receives fixes.

## Reporting a vulnerability

Please do **not** open a public issue for security problems.
Use GitHub's private vulnerability reporting instead:
<https://github.com/thanhan92f1/rdap-dotnet/security/advisories/new>

You should get a first answer within a week. Useful details: the query, the
server response (redact personal data), the .NET version and the library
version.

RDAP responses come from servers you do not control. Problems such as a
response that makes the client hang, allocate unbounded memory, follow an
unexpected redirect or crash the parser are in scope.
