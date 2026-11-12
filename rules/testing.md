# Testing

Tests come with the code, in the same change.

## One test project

`tests/Innovayse.Hostpanel.Plugins.NameAm.Tests` uses xUnit and FluentAssertions. Its folders mirror the source layers:

| Folder | What it covers |
|---|---|
| `Domain/` | connections, domain names, contacts, zones, prices and secret printing, as pure functions |
| `Application/` | the registrar operations, the connection test and the SDK contract checks, against the real Infrastructure code and a stand-in Name.am |
| `Infrastructure/` | the readers of the registrar's replies and the wire spelling of its API |
| `Architecture/` | the layer rule, below |
| `Fixtures/` | the stand-in Name.am, the scripted handler and streams, the transport, the harness, the capturing logger, the invented samples and `Presence` (no `!` in a test), documented like any other code |
| `Support/` | `PluginFiles`: the one place the tests read repository files, such as the root, the manifest, the changelog, images and the WebP header |

`PluginManifestTests`, `PluginListingTests`, `ReleaseMetadataTests` and `OwnershipTests` stay at the root of the test project.

## No network, no host, no mocks of our own code

- Name.am is replaced by an in-process HTTP handler behind the SDK's `IPanelTransport`. It keeps the domains of an invented account, so a repeat meets the state the first call left. A test never calls the real registrar and never needs real credentials.
- One assertion style: FluentAssertions in every test, never `Assert.*`. A test that expects an exception names its exact type (`ThrowExactlyAsync<T>` or `ThrowExactly<T>`), never a base type. A test never uses the null-forgiving operator: a value it expects is taken with `Present()`. A status is an `HttpStatusCode` and a media type comes from `MediaTypeNames`. The deadline runs on a `FakeTimeProvider`.
- Do not mock our own types. Use the real plugin and the real client with a fake for the outside edge (the HTTP transport).
- Fixtures contain invented servers, users and keys that cannot work anywhere.

## Tests every change keeps green

- The manifest tests: `plugin.json` parses, its version equals the project version, its entry point implements `IRegistrarOperationsPlugin` in the plugin assembly, its capabilities agree with the implemented interfaces, its setting keys are the keys the host already stores.
- The behaviour tests: every operation against a registrar that accepts, refuses, does not hold the domain and cannot be read, and that a secret, a contact detail or the registrar's sentence never appears in a result, a log line or an exception message.
- The contract tests: `RegistrarContract` from the SDK against a stand-in that behaves as the real registrar does, keeping the state each call leaves.
- The architecture test (`Architecture/LayerDependencyTests`): Domain references neither Application nor Infrastructure; Application references no Infrastructure type except in the entry point, which composes the client; every type lives in a layer.

## Running

Needs the .NET 8 SDK only.

```bash
dotnet test
```

CI runs the same command with warnings as errors.
