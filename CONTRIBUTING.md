# Contributing

Thanks for helping.

## Build and test

```bash
dotnet build
dotnet test tests/Rdap.Tests --filter "Category!=Live"
dotnet format src/Rdap/Rdap.csproj --verify-no-changes
```

The default test run never touches the network: every server response is a
canned JSON document under `tests/Rdap.Tests`. Tests that talk to real RDAP
servers carry `[Trait("Category", "Live")]` and run in a separate,
non-blocking CI step:

```bash
dotnet test tests/Rdap.Tests --filter "Category=Live"
```

## Guidelines

1. Warnings are errors (`TreatWarningsAsErrors`, .NET analyzers, code style).
2. Keep the library free of reflection-based serialization so it stays
   trimming and Native AOT friendly; add new models to `RdapJsonContext`.
3. Use documentation addresses in tests and docs: `example.com`,
   `192.0.2.0/24`, `2001:db8::/32`, AS64496-64511.
4. Add a test for every bug fix and update `CHANGELOG.md`.
