# Hostpanel Name.am plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/) |
[Name.am on the plugin marketplace](https://plugins-hostpanel.innovayse.com/plugins/nameam) |
[Discord](https://discord.gg/NfqTkyTgD)

Owned and published by Innovayse. The domain registrar [Name.am](https://name.am), the reseller of Armenian domains, for [Hostpanel](https://github.com/innovayse/hostpanel), as an installable registrar plugin. It is built only against the published [`Hostpanel.Sdk`](https://www.nuget.org/packages/Hostpanel.Sdk) package (pinned to 3.6.0) and does not reference the host. The code was moved out of the Hostpanel host, which is why it keeps the licence of the host (`AGPL-3.0`) and the notice of its contributors.

## What it does

The plugin implements `IRegistrarOperationsPlugin` and `IRegistrarWhoisPlugin` of the SDK and lists the capabilities `registrarOperations` and `registrarWhois`.

| Operation | How |
|---|---|
| `CheckAvailabilityAsync` | `POST /client/domains/check`. A name the answer does not mention is not available. |
| `RegisterAsync` | Reads the domain list first and answers already applied for a name the account holds; otherwise buys a `domain_registration` cart item with the contact for the four roles and the nameservers. |
| `TransferAsync` | The same, for a `domain_transfer` item with the authorization code, always on the one year transfer plan. |
| `RenewAsync` | Reads the domain list: not found for a name the account does not hold, already applied when the listed expiry is at or past the held expiry plus the years, otherwise buys a `domain_renew` item on the renew plan of the term. |
| `CheckDomainActiveAsync` | Reads the domain list; the order keeps polling until Name.am reports the status `active`. |
| `GetEppCodeAsync` | `GET /client/domains/{name}/transfer`. |
| `InitiateOutgoingTransferAsync`, `SetRegistrarLockAsync`, `SetWhoisPrivacyAsync`, `SetNameserversAsync`, `SetContactAsync` | One `PUT /client/domains/{name}` that sets the wanted state, so a repeat ends in the same state. |
| `GetContactAsync` | The registrant block of the domain list. |
| `GetDnsRecordsAsync`, `AddDnsRecordAsync`, `UpdateDnsRecordAsync`, `DeleteDnsRecordAsync` | Name.am has no call for one record, so a change reads the whole zone, edits it and writes it back. See DNS below. |
| `GetTldPricingAsync` | `GET /client/products`, in AMD, exactly as stated. |
| `GetWhoisAsync` | The domain list entry of the name: registrant, creation and expiry. |
| `TestConnectionAsync` | Signs in. Not configured, authentication failed and unreachable are answers, not exceptions. |
| `CancelTransferAsync`, `SetAutoRenewAsync` | Not supported: Name.am has no call for either. Nothing is sent. |

Name.am has no e-mail forwarding and no DNS management or automatic renewal switch, so the plugin implements neither `IRegistrarEmailForwardingPlugin` nor `IRegistrarDnsManagementPlugin`; the host treats both as not supported.

## Install

1. Download `nameam-<version>.zip` and its `.sha256` file from the plugin page on the [plugin marketplace](https://plugins-hostpanel.innovayse.com/plugins/nameam). The signing key id and its public key are published with the download. Check the download first: `sha256sum -c nameam-<version>.zip.sha256`.
2. Make the server trust that key. Add the public key under `PluginSigning:OperatorKeys`, then restart:

   ```text
   PluginSigning__OperatorKeys__0__KeyId=<key id published with the download>
   PluginSigning__OperatorKeys__0__PublicKey=<public key published with the download>
   ```

3. In the admin panel open **Plugins**, upload the zip, then restart the server from the banner.
4. Open **Integrations**, find Name.am, fill in the settings and enable it.

### Settings

The keys are the ones the host already stores for Name.am, so values saved before the move keep working.

| Key | Type | Required | Meaning |
|---|---|---|---|
| `email` | text | yes | The e-mail address of the Name.am reseller account. |
| `password` | secret | yes | The password of the account. |
| `api_url` | url | no | The address of the API. Empty means `https://api.name.am`. Only `https` addresses with no embedded login are accepted, because the password travels to it. |
| `test_mode` | boolean | no | Adds `testmode=1` to every request, the sign in included, so no real domain is bought. |

The host fills `RegistrarConnection` from these settings: `email` is the account name, `password` is the API key, `api_url` and `test_mode` keep their names. An account that is missing, or an address that is not allowed, is refused as access denied and nothing is sent.

## Behaviour the contract fixes

- **No state between calls.** Each operation signs in once and uses the token for its own requests only. The host provider kept one token for the whole process.
- **Outcomes, not exceptions.** A refusal, a domain the account does not hold and an operation Name.am does not have are outcomes. The plugin throws only when it does not know what happened: a server error, a timeout, a request that cannot be sent, or an answer that is not the API of Name.am. The host then retries, which is safe because of the next point.
- **A retry never buys twice.** Register and transfer ask the domain list first, and again after a refusal other than funds or rights, so a lost answer is not a second purchase. A renewal compares the listed expiry with the one the host held.
- **No guessing.** A purchase counts as bought only when the answer lists the item. A list that is not in the documented shape is never read as "no such domain". A price that cannot be read, or that Name.am states twice with different values, is left out. Dates that cannot be read are absent, not invented. Prices are read exactly and never rounded.
- **Secrets and personal data.** The password, the token, the authorization code and the contact never appear in a log line, a result, a `ToString`, an exception message or an address. Logs carry the name of the call and the status number only; the text of Name.am is matched and dropped, and domain names are not logged.

### DNS

The zone is read from the `records` of the domain list and written back with `action: CREATE` on every record. Records are found by type, host and value; the host keeps no registrar side id. A record of a type the host has no value for (for example CAA) is not listed but is written back untouched. A zone with a record the plugin cannot read, or a domain entry with no `records` member, is never rewritten: the call throws, because the write would drop records. Adding a record that is already there and deleting one that is gone are already applied.

## Differences from the built in provider of the host

These are the behaviour changes of the move. The same list is in `CHANGELOG.md`.

1. **Account and address.** The settings come with every call. The `NameAm` configuration section, its startup validation and the process wide token store are gone. Plain `http` addresses and addresses with embedded login are refused.
2. **Refusals are reasons, not error codes.** An account that is not configured or is rejected is `AccessDenied` (the host returned `REGISTRAR_NOT_CONFIGURED`, answered a read with nothing, and threw for the availability check). Insufficient funds, a name that cannot be bought and an unknown cause are `InsufficientFunds`, `DomainUnavailable` (`TransferNotAllowed` for a transfer) and `Other`. A rejected right (401, 403) is `AccessDenied`.
3. **Unknown outcomes throw.** A server error, a timeout, a status 408 or 429, a body that is not JSON, and a purchase answer that lists nothing used to become a failed result (`REGISTRAR_ORDER_UPSTREAM_FAILED`); they now throw, so the host retries instead of refusing an order that may have been placed. A 408 or 429 from Name.am is no longer counted as a refusal.
4. **No retry layer.** The resilience profile of the host (retried GET and PUT, its own timeouts) is gone. The transport of the host has no retry rule and owns the timeouts.
5. **Register.** The domain list is read before the purchase, not only after a refusal. A new registration answers no expiry (the host computed now plus the years from its clock). All nameservers are sent (the host sent the first two). A term below one year is refused. A name without a suffix is `TldNotSupported`. The WHOIS privacy and automatic renewal flags of the order are still not sent with the order, as before.
6. **Transfer.** A blank authorization code is `EppCodeInvalid` without a request. A transfer that is under way or complete is already applied.
7. **Renew.** The domain list is read first: a name the account does not hold is not found, and a renewal that is already in the expiry is already applied. The host had neither. A refused renewal still never turns into a success.
8. **Pending domains.** `CheckDomainActiveAsync` answers an order that keeps polling or a live one, and not found for a name the account does not list. The host answered failed results (`REGISTRAR_DOMAIN_NOT_ACTIVE`, `REGISTRAR_DOMAIN_NOT_FOUND`). A live domain without a readable expiry answers none; the host invented now plus one year.
9. **Automatic renewal.** Not supported. The host logged a line and answered success without changing anything.
10. **E-mail forwarding and the DNS management switch.** Not implemented, so not supported. The host answered success without doing anything.
11. **Nameservers, lock, privacy.** An unknown domain is not found (a 404 on the change). An empty nameserver list, or a blank nameserver, is refused without a request.
12. **Authorization code.** A domain with no code is refused (the host returned nothing); an unknown domain is not found.
13. **Contacts.** Setting a contact refuses an incomplete one without a request (the host checked only orders). Reading a contact of a domain with no contact block is not found.
14. **DNS.** Records are found by type, host and value, not by host and type (update) or by position (delete). Record types the host has no value for are kept on write; the host dropped them. A zone that cannot be read is not rewritten. A record without a type or content is unreadable (the host defaulted the type to `A`). An incomplete record is refused. Add and delete are idempotent.
15. **Prices.** The top level domain is lower case without a leading dot. A plan whose term cannot be read is skipped (the host assumed one year). A term with two different prices is left out. A product with no usable price is not listed. An answer that is not a list throws (the host answered an empty list).
16. **WHOIS.** A domain without a creation or expiry date throws (the host answered the minimum and maximum dates).
17. **Availability.** An answer that is not a list throws (the host answered "not available").
18. **Lists.** A domain list that is not in the documented shape throws (the host read it as an empty list). A list that does not end within 500 pages throws.
19. **Connection test.** It reports not configured, authentication failed or unreachable. The host probe only signed in and threw.
20. **Logs and printing.** The host logged domain names, years and statuses. The plugin logs the call and the status number only. The contact and login wire records now print masked; the host's contact record printed everything.

## Removing the built in provider from the host

The host removal is a separate change in the Hostpanel repository and it deletes the provider completely. These are the places that name Name.am today:

- **Backend, delete**
  - `backend/src/Innovayse.Hostpanel.Infrastructure/Integrations/NameAm/` (all 13 files: `NameAmClient`, `NameAmRegistrarProvider`, `NameAmTokenStore`, `NameAmConnectionProbe`, the eight `NameAm*Wire` records and `Settings/NameAmOptions`).
  - `backend/tests/Innovayse.Hostpanel.Integration.Tests/Adapters/Integrations/NameAm/NameAmRegistrarProviderTests.cs`.
- **Backend, edit**
  - `Infrastructure/DependencyInjection.cs`: the two `using` lines (22, 23), the registrations at lines 743 to 770 (`IRegistrarProvider`, `NameAmRegistrarProvider`, `NameAmConnectionProbe`, the `NameAmTokenStore` singleton, the `NameAmClient` typed client with `AddNameAmResilience()`, and the `NameAmOptions` binding with its startup check).
  - `Infrastructure/Registrar/RegistrarProviderFactory.cs`: the `using`, the `_nameAm` field, the constructor parameter and the `RegistrarModule.NameAm` arm.
  - `Infrastructure/Resilience/Extensions/HttpClientResilienceExtensions.cs`: `NameAmRepeatablePostPaths`, `AddNameAmResilience`, `IsNameAmRepeatable`.
  - `Infrastructure/Resilience/Settings/HttpResilienceOptions.cs`: the `NameAm` profile (line 291) and its entry in the profile list (line 425); `HttpBackstopTimeouts.cs`: the Name.am mention in the registrar timeout summary.
  - `Domain/Domains/Enums/RegistrarModule.cs`: the value `NameAm = 0` (stored in `TldConfig` rows: they need a mapping to the plugin before the value goes).
  - `Domain/Settings/IntegrationSlugs.cs`: `NameAm = "nameam"`.
  - `Application/Admin/Integrations/Common/IntegrationCatalogue.cs`: the `IntegrationSlugs.NameAm` entry (its fields `email`, `password`, `api_url`, `test_mode` and the secret list `email`, `password`).
  - `Application/Domains/Registrar/RegistrarProviderResolver.cs`: `DefaultModule = RegistrarModule.NameAm`.
  - `Infrastructure/Demo/DemoCatalogueSeeder.cs` (line 304) and `Infrastructure/Persistence/DevDataSeeder.cs` (lines 817 to 822, the registrar name `"Name.am"`).
  - The comment at line 469 of the other built in registrar provider under `Infrastructure/Integrations/`, which points at the Name.am contact method.
  - Settings stored under `integration:nameam:*` keep their keys: the plugin id is `nameam` and the keys are unchanged.
- **Backend tests, edit** (every `RegistrarModule.NameAm`, `"nameam"` or `"Name.am"` fixture): `Domain.Tests/Domains/RegisteredDomainTests.cs`, `TldConfigTests.cs`, `Settings/SecretSettingKeysTests.cs`; `Integration.Tests/Admin/Integrations/SaveIntegrationConfigTests.cs`, `TestIntegrationConnectionTests.cs`; `Billing/ProcessRenewalsCronTests.cs`, `RaiseClientRenewalInvoicesTests.cs`; `Domains/CreateTldConfigTests.cs`, `GetTldPricingTests.cs`, `GetTldRenewPriceTests.cs`, `ImportTldPricingTests.cs`, `RegistrarRoutingTests.cs`, `RenewMyDomainTests.cs`, `SyncTldCostPricesNowTests.cs`, `SyncTldCostPricesTests.cs`, `UpdateTldConfigTests.cs`; `Fixtures/DefaultRegistrarProviderFactory.cs`, `Fixtures/DomainsTestSeeds.cs`; `Orders/FulfillPaidOrderTests.cs`, `PlaceOrderTests.cs`.
- **Admin, delete**: `admin/public/integrations/nameam.svg`.
- **Admin, edit**: `admin/src/types/integration.ts` (`Nameam`), `types/integrationmeta.ts` (the `nameam` entry, lines 66 to 76), `types/registrarmodule.ts` (`NameAm`), `views/TldConfigFormView.vue` (lines 65, 91), `views/TldConfigsView.vue` (lines 94, 101, 114), the `nameam` block and `nameAm` label in `locales/{en,ru,hy}/integrationMeta.json` and `settings.json`, and the tests `tests/stores/tldConfigs.test.ts`, `tests/views/TldConfigFormView.test.ts`, `tests/views/TldConfigsView.test.ts`.
- **Docs**: `README.md` lines 85, 103 and 112 (the registrars list), the Name.am lines in `CHANGELOG.md` history stay as history, and `rules/project.md` where it names the built in provider.
- **Not removable yet**: the seeders and the default registrar module assume Name.am is available, so the removal needs the host to select a registrar plugin by id first.

## Brand assets

The Name.am name and logo belong to their owner and are used here only to identify the integration, unaltered. `assets/icon.svg` is `https://name.am/img/logo.svg` from name.am, with only the `role="img"` attribute and the title `Name.am` added. The cover and the screenshots in `screenshots/` show the same file on a white panel (the wordmark is dark), with their editable sources in `design/`. They are 1600 by 1000 pixels, and `PluginListingTests` pins that size.

## Security

- The password, the token, the authorization code and the contact are never written to a log, a result, an exception message, a `ToString` or an address.
- The text of Name.am is matched to find a cause and then dropped.
- The password is sent only to an `https` address without embedded login, and only in the body of the sign in.
- Report vulnerabilities privately to Innovayse; do not open a public issue with credentials in it.

## Develop

Needs the .NET 8 SDK and nothing else: no Hostpanel checkout, no running host and no network access to Name.am. Name.am is replaced by a stand-in at the HTTP boundary in the tests, which keeps the domains of an invented account so a repeat meets the state the first call left. The checks of the SDK's `RegistrarContract` run against it.

```bash
dotnet build -c Release
dotnet test -c Release --no-build
```

Layout:

```text
src/Innovayse.Hostpanel.Plugins.NameAm/        the plugin project: Domain, Application, Infrastructure
tests/Innovayse.Hostpanel.Plugins.NameAm.Tests/ tests that mirror the layers, plus the architecture test
plugin.json                                    manifest version 2
assets/icon.svg                                the plugin icon named by "icon" in plugin.json
screenshots/nameam-cover.webp                  the cover image the marketplace shows, shipped in the package
design/                                        the editable SVG sources of the cover and the screenshots (not packaged)
scripts/package.sh                             stages the folder that is signed and zipped
rules/                                         the house rules, read them before a change
.github/workflows/                             ci.yml and release.yml
```

Dependencies point inward only. See [CONTRIBUTING.md](CONTRIBUTING.md) and [rules/README.md](rules/README.md).

## Signing and release

1. Bump `version` in `plugin.json` and `Version` in the project (a test fails when they differ) and add a `CHANGELOG.md` section headed `## [X.Y.Z]` with at least 10 characters of notes.
2. Merge, then push a tag `v<version>` that equals the manifest version.
3. `release.yml` builds and tests without any secret, then a job in the protected `release` environment signs the staged folder and attaches the signed zip and its checksum to a GitHub release. The `publish` job uploads that zip to the plugin marketplace under the plugin id `nameam`.

The signing tool is checked out from the public Hostpanel repository at the commit held in the repository variable `HOSTPANEL_SIGNER_REF`. One-time setup of the repository: the `release` environment (restricted to `v*` tags, with a reviewer), its secrets `PLUGIN_SIGNING_KEY`, `PLUGIN_SIGNING_KEY_ID` and `HOSTPANEL_PLUGINS_API_KEY`, and the variables `HOSTPANEL_SIGNER_REF` and `HOSTPANEL_PLUGINS_API_URL`. The private key is never committed.

## Licence

GNU Affero General Public License v3.0 or later, the same as Hostpanel. See [LICENSE](LICENSE) and [NOTICE](NOTICE).
