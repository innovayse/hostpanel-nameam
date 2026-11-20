# Removing the built in Name.am provider from the host

The host removal is a separate change in the Hostpanel repository and it deletes the provider completely. The host still carries its own Name.am provider at the time of writing, so nothing below has been done yet. These are the places that name Name.am today. Find them by the names, not by position.

- **Backend, delete**
  - `backend/src/Innovayse.Hostpanel.Infrastructure/Integrations/NameAm/` (all 13 files: `NameAmClient`, `NameAmRegistrarProvider`, `NameAmTokenStore`, `NameAmConnectionProbe`, the eight `NameAm*Wire` records and `Settings/NameAmOptions`).
  - `backend/tests/Innovayse.Hostpanel.Integration.Tests/Adapters/Integrations/NameAm/NameAmRegistrarProviderTests.cs`.
- **Backend, edit**
  - `Infrastructure/DependencyInjection.cs`: the two `using` lines, the registrations of the Name.am provider (`IRegistrarProvider`, `NameAmRegistrarProvider`, `NameAmConnectionProbe`, the `NameAmTokenStore` singleton, the `NameAmClient` typed client with `AddNameAmResilience()`, and the `NameAmOptions` binding with its startup check).
  - `Infrastructure/Registrar/RegistrarProviderFactory.cs`: the `using`, the `_nameAm` field, the constructor parameter and the `RegistrarModule.NameAm` arm.
  - `Infrastructure/Resilience/Extensions/HttpClientResilienceExtensions.cs`: `NameAmRepeatablePostPaths`, `AddNameAmResilience`, `IsNameAmRepeatable`.
  - `Infrastructure/Resilience/Settings/HttpResilienceOptions.cs`: the `NameAm` profile and its entry in the profile list; `HttpBackstopTimeouts.cs`: the Name.am mention in the registrar timeout summary.
  - `Domain/Domains/Enums/RegistrarModule.cs`: the value `NameAm = 0` (stored in `TldConfig` rows: they need a mapping to the plugin before the value goes).
  - `Domain/Settings/IntegrationSlugs.cs`: `NameAm = "nameam"`.
  - `Application/Admin/Integrations/Common/IntegrationCatalogue.cs`: the `IntegrationSlugs.NameAm` entry (its fields `email`, `password`, `api_url`, `test_mode` and the secret list `email`, `password`).
  - `Application/Domains/Registrar/RegistrarProviderResolver.cs`: `DefaultModule = RegistrarModule.NameAm`.
  - `Infrastructure/Demo/DemoCatalogueSeeder.cs` and `Infrastructure/Persistence/DevDataSeeder.cs` (the registrar name `"Name.am"` in the sample domains).
  - The comment in the other built in registrar provider under `Infrastructure/Integrations/`, which points at the Name.am contact method.
  - `Infrastructure/Integrations/Telegram/Settings/TelegramOptions.cs`: the remark that Telegram is optional "in the same way Name.am is".
  - Settings stored under `integration:nameam:*` keep their keys: the plugin id is `nameam` and the keys are unchanged.
  - Stored domains keep their `RegistrarRef`: the plugin addresses a domain by its name and never reads the reference, so no row needs a migration. The plugin keeps its own session token in the plugin data store, so the host needs nothing for it.
- **Backend tests, edit** (every `RegistrarModule.NameAm`, `"nameam"` or `"Name.am"` fixture): `Domain.Tests/Domains/RegisteredDomainTests.cs`, `TldConfigTests.cs`, `Settings/SecretSettingKeysTests.cs`; `Integration.Tests/Admin/Integrations/SaveIntegrationConfigTests.cs`, `TestIntegrationConnectionTests.cs`; `Billing/ProcessRenewalsCronTests.cs`, `RaiseClientRenewalInvoicesTests.cs`; `Domains/CreateTldConfigTests.cs`, `GetTldPricingTests.cs`, `GetTldRenewPriceTests.cs`, `ImportTldPricingTests.cs`, `RegistrarRoutingTests.cs`, `RenewMyDomainTests.cs`, `SyncTldCostPricesNowTests.cs`, `SyncTldCostPricesTests.cs`, `UpdateTldConfigTests.cs`; `Fixtures/DefaultRegistrarProviderFactory.cs`, `Fixtures/DomainsTestSeeds.cs`; `Orders/FulfillPaidOrderTests.cs`, `PlaceOrderTests.cs`.
- **Admin, delete**: `admin/public/integrations/nameam.svg`.
- **Admin, edit**: `admin/src/types/integration.ts` (`Nameam`), `types/integrationmeta.ts` (the `nameam` entry,), `types/registrarmodule.ts` (`NameAm`), `views/TldConfigFormView.vue`, `views/TldConfigsView.vue`, the `nameam` block and `nameAm` label in `locales/{en,ru,hy}/integrationMeta.json` and `settings.json`, and the tests `tests/stores/tldConfigs.test.ts`, `tests/views/TldConfigFormView.test.ts`, `tests/views/TldConfigsView.test.ts`.
- **Docs**: `README.md` (the registrars list), the Name.am lines in `CHANGELOG.md` history stay as history, and `rules/project.md` where it names the built in provider.
- **Not removable yet**: the seeders and the default registrar module assume Name.am is available, so the removal needs the host to select a registrar plugin by id first.
