# Hostpanel Name.am plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/) |
[Name.am on the plugin marketplace](https://plugins-hostpanel.innovayse.com/plugins/nameam) |
[Discord](https://discord.gg/NfqTkyTgD)

Owned and published by Innovayse. The domain registrar [Name.am](https://name.am), the reseller of Armenian domains, for [Hostpanel](https://github.com/innovayse/hostpanel), as an installable registrar plugin. It is built only against the published [`Hostpanel.Sdk`](https://www.nuget.org/packages/Hostpanel.Sdk) package (pinned to 3.19.0, which needs Hostpanel 0.12.0) and does not reference the host. The code was moved out of the Hostpanel host, which is why it keeps the licence of the host (`AGPL-3.0-or-later`) and the notice of its contributors.

## What it does

The plugin implements `IRegistrarOperationsPlugin`, `IRegistrarWhoisPlugin`, `IRegistrarDomainListPlugin`, `IRegistrarDnssecPlugin` and `IRegistrarBalancePlugin` of the SDK and lists the capabilities `registrarOperations`, `registrarWhois`, `registrarDomainList`, `registrarDnssec` and `registrarBalance`. It also implements `IPluginStatus`, so the Integrations page shows whether Name.am accepts the saved settings.

| Operation | How |
|---|---|
| `CheckAvailabilityAsync` | `POST /client/domains/check`. A name the answer does not mention is not available. The answer is read as the map keyed by the name that the documentation shows and as a list. A name the answer calls not valid carries the reason `InvalidName`. An available name the answer calls premium is reported as not available with the reason `Premium` and no price: the answer states no currency for its price, so none is guessed. |
| `RegisterAsync` | Reads the domain list first and answers already applied for a name the account holds; otherwise buys a `domain_registration` cart item with the registrant, administrative, technical and billing contacts the host gives (a role without one takes the registrant) and the nameservers. When WHOIS privacy is asked for, one `PUT /client/domains/{name}` turns it on right after the purchase, because the cart has no field for it. The automatic renewal of Name.am is not switched on by a registration. See below. |
| `TransferAsync` | The same, for a `domain_transfer` item with the authorization code, always on the one year transfer plan, with the contacts of the four roles. A transfer that asks for WHOIS privacy is refused as `Other` with nothing sent, see below. |
| `RenewAsync` | Reads the domain list: not found for a name the account does not hold, already applied when the listed expiry is at or past the held expiry plus the years, otherwise buys a `domain_renew` item on the renew plan of the term. A refusal that may follow an earlier attempt is checked against the domain list again. Without the expiry the host held there is nothing to compare, so a repeat of that call buys again. When the host holds an expiry and the list shows none, the renewal is refused as `Other` and nothing is bought. |
| `CheckDomainActiveAsync` | Reads the domain list; the order keeps polling until Name.am reports the status `active`. |
| `GetEppCodeAsync` | `GET /client/domains/{name}/transfer`. |
| `InitiateOutgoingTransferAsync`, `SetRegistrarLockAsync`, `SetWhoisPrivacyAsync`, `SetAutoRenewAsync`, `SetNameserversAsync`, `SetContactAsync` | One `PUT /client/domains/{name}` that sets the wanted state, so a repeat ends in the same state. `SetContactAsync` sends the registrant, administrative, technical and billing contacts. |
| `GetDnssecAsync`, `SetDnssecAsync` | The `dnsSec` records of the domain list, and `PUT /client/domains/{name}` with the complete set (an empty set turns DNSSEC off). A record that cannot be read throws, because a record left out would read as DNSSEC being off. |
| `GetBalanceAsync` | The `balance` and `currency` of `GET /client/user`, the profile of the account, which the documentation of Name.am says carries the balance. A profile without a number of zero or more, or without a three letter currency, throws (`UnreadableBalance`) instead of reporting a guess. Name.am answers a purchase with too little balance as a transaction with the status `failed`, which the plugin already reads as `InsufficientFunds`; no balance is read before a purchase, because the price in the check answer states no currency and a pre-check could refuse an order Name.am would take. |
| `GetContactAsync` | The registrant block of the domain list. |
| `GetDnsRecordsAsync`, `AddDnsRecordAsync`, `UpdateDnsRecordAsync`, `DeleteDnsRecordAsync` | Name.am has no call for one record, so a change reads the whole zone, edits it and writes it back. See DNS below. |
| `GetTldPricingAsync` | `GET /client/products`, in AMD, exactly as stated. |
| `GetWhoisAsync` | The domain list entry of the name: registrant, creation and expiry. |
| `ListDomainsAsync` | One page of `GET /client/domains` per call: the domain names and their expiry. The cursor is the number of the next page, the last page has none, and a cursor that is not a positive whole number is refused as `Other`. The registrar reference of a listed domain is its name. A page with an entry that has no name or an invalid one throws (`NotApi`) instead of leaving the entry out. |
| `TestConnectionAsync`, `GetStatusAsync` | Signs in with a password, or reads `GET /client/user` with an API key. Not configured, authentication failed and unreachable are answers, not exceptions. The status says whether a key or a password was accepted, and never carries either. |
| `CancelTransferAsync` | Not supported: Name.am has no call for it. Nothing is sent. |

Name.am has no e-mail forwarding, no DNS management switch and no call for child nameservers (glue records), so the plugin implements none of `IRegistrarEmailForwardingPlugin`, `IRegistrarDnsManagementPlugin` and `IRegistrarChildNameserversPlugin` of the SDK, and the host treats them as not supported. Hosting and SSL products of the cart are a different plugin type and are not sold by this registrar plugin. Whether `.am` needs registry attributes is still an open question for Name.am (see below, verify against the vendor docs). The name the module `NameAm` of older domain and TLD rows is matched to the plugin id `nameam` by the host without regard to letter case, and a test pins that the id stays `nameam`. Also, the plugin implements neither `IRegistrarEmailForwardingPlugin` nor `IRegistrarDnsManagementPlugin`; the host treats both as not supported. Name.am has no call that suggests names (its marketplace lists domains for sale, which is not that), so `IRegistrarSuggestionsPlugin` is not implemented either.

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
| `email` | text | no | The e-mail address of the Name.am reseller account. It is needed with a password and ignored with an API key. |
| `password` | secret | yes | An API key (create one in Name.am under Settings, API Keys; it starts with `nk_live_`) or the password of the account. A key is the bearer of every request as it stands, with no sign in and no stored token. A password is exchanged for a token at sign in. |
| `api_url` | url | no | The address of the API. Empty means `https://api.name.am`. Only `https` addresses with no embedded login are accepted, because the credential travels to it. |

The host builds `RegistrarConnection` from these settings by the `connectionRole` each declares in `plugin.json`: `email` is the `accountName`, `password` the `apiKey` and `api_url` the `apiUrl`. The SDK allows each role once, so the key and the password share the one secret setting, and the plugin tells them apart by the prefix `nk_live_` that Name.am gives its keys. A credential that is missing, a password without an e-mail, or an address that is not allowed, is refused as access denied and nothing is sent.

There is no test mode setting. Earlier versions offered `test_mode` and added `testmode=1` to every request, promising that no real domain is bought. The documentation of Name.am shows no test mode, no sandbox and no such parameter, so the promise could not be kept and the setting is gone. **A value saved for it is ignored, and every request is now real: a registration, a transfer or a renewal buys the domain and charges the account, even where test mode was saved as on.** Use a separate account with a small balance to try the plugin.

## Behaviour the contract fixes

- **The token lives in the plugin store, not in memory.** The plugin keeps no state in the process. The access token of Name.am is kept in the plugin data store of the host (`IPluginStore`, taken by the constructor), under one key per connection: `nameam:token:` and a SHA-256 digest of the address and the account, so the key never names the account. An operation resumes on the kept token and signs in only when none is kept. An API key needs none of this: it is sent as the bearer as it stands, nothing is kept for it, and a key Name.am rejects is answered as access denied, on a read as on a change. A request Name.am answers with 401 renews the token with one sign in, saves it, and is sent once more, which cannot buy twice because Name.am turns an expired token away before it looks at the request. When another operation has already saved a different token, that one is used and nothing is sent. A connection test always signs in. When Name.am rejects the account, the kept token is dropped. Two operations that find the token rejected at the same moment may each sign in; the last token saved is kept. This is accepted on purpose, not serialised: Name.am accepts every token it issued, the plugin holds no state in memory to serialise with, and a test pins that both operations succeed and one token is kept. The token is a secret in the data store of the host and is removed when the host purges the data of the plugin.
- **Domains the host stored before the move keep working.** The plugin reads the same settings keys (`email`, `password`, `api_url`, under `integration:nameam:*`) and addresses a domain by its name only, as the host provider did. The registrar reference the host stored for a domain (the domain name, since Name.am has no id of its own) is never read, so a domain registered or transferred through the host provider is found, renewed and changed without any migration of the stored rows.
- **Outcomes, not exceptions.** A refusal, a domain the account does not hold and an operation Name.am does not have are outcomes. The plugin throws only when it does not know what happened: a rate limit, a server error, a timeout, a request that cannot be sent, a wrong route, or an answer that is not the API of Name.am. The failure is a `NameAmUnavailableException` or a `NameAmUnexpectedReplyException`, each with a kind and a fixed phrase. The host then retries, which is safe because of the next point.
- **A retry never buys twice.** Register and transfer ask the domain list first, and again after a refusal other than funds or rights, so a lost answer is not a second purchase. A renewal compares the listed expiry with the one the host held, and does so again after a refusal that is not about funds or rights.
- **No guessing.** A purchase counts as bought only when the answer lists the item; an error object in a 200 answer is declined as `Other` without its text being read. A list that is not in the documented shape is never read as "no such domain". A price that cannot be read, or that Name.am states twice with different values, is left out. Dates that cannot be read are absent, not invented. Prices are read exactly and never rounded.
- **A renewal needs an expiry to compare.** When the host holds an expiry but Name.am lists the domain without one, a repeat cannot be recognised, so nothing is bought blind and the renewal is refused as `Other`. The host used to retry such a call for ever, because the plugin threw. A refusal ends the attempt and the host reports it, which is the decision: renewing blind could charge twice, retrying never ends, and a renewal that did happen shows in the list once Name.am states an expiry again, where the next renewal of the domain finds it. A host that holds no expiry has nothing to compare and renews at once.
- **WHOIS privacy on a registration is set after the purchase.** The cart item of Name.am has no field for it, and `PUT /client/domains/{name}` takes it. A registration that asks for privacy buys the domain and then sends one change that turns it on. When Name.am does not take that change, for example because the new domain is still pending, the call throws a `NameAmUnexpectedReplyException` (kind `SettingsNotApplied`), although the domain is bought: the host creates no row for a refusal, so an answer of refused would leave a bought domain unknown to the host and the privacy off. A throw is the contract's answer for an operation that does not know the outcome, so the host repeats the call, and the repeat finds the domain, buys nothing and sets the privacy again, answering already applied.
- **A registration never switches on the automatic renewal of Name.am.** The host renews its domains itself: it raises the renewal invoice of a domain with automatic renewal and calls `RenewAsync` once the invoice is paid. A renewal by Name.am as well would charge the account twice, so the `AutoRenew` choice of a registration is not sent. Only `SetAutoRenewAsync`, called on purpose, changes that switch.
- **WHOIS privacy on a transfer is refused, not dropped.** A transfer takes days and the domain is not in the account to change until it ends, so the switch cannot be set after the purchase, and the cart has no field for it. The choice is answered with a refusal (`Other`) before anything is sent, so a domain is never moved without the privacy the customer paid for. When Name.am documents a way to ask for it with a transfer, it is sent instead of refused.
- **Extended attributes are refused, not dropped.** A registration, a transfer or a contact change that carries extended attributes is refused as `Other` before anything is sent, because no field of Name.am that carries registry attributes is documented and ordering without them would register a domain without what the registry asked for. The public documentation shows no such field on the cart item or on the domain update, and whether `.am` or `.հայ` needs any is an open question for Name.am (innovayse/hostpanel-nameam#16); when it is known they are sent instead of refused. The agreement flag of the order is not sent, because Name.am has no consent field the plugin knows.
- **Each role has its own contact.** A registration, a transfer and a contact change send the registrant, administrative, technical and billing contacts the host gives, as the four blocks the documentation of Name.am shows. A role the host has no contact for takes the registrant, which is what was always sent for every role. A contact that is not complete is refused as `ContactInvalid` before anything is sent. `NameAmUnsupportedInput` is the one check of the extended attributes above, for the three operations.
- **Names are written in one form.** A name is trimmed, written in lower case and every label is converted to its ASCII form (`example.հայ` becomes `example.xn--y9a3aq`), after the label rules (letters, digits and hyphens, no hyphen at either end, at most 63 characters per label and 253 in all). Check, register, transfer, renew and every change use that form, and the domain list is compared in it, so a name Name.am lists in its own script matches. Verify against the vendor docs whether Name.am wants the script or the ASCII form of an Armenian name in the cart and in the path of a domain; the plugin sends the ASCII form.
- **Redirects.** The plugin only rejects an answer after a redirect: it checks that the answer came from the host, scheme and port it called, and refuses it otherwise, but by then the request has already been sent. The transport of the host must therefore not follow redirects.
- **Secrets and personal data.** The password, the token, the authorization code and the contact never appear in a log line, a result, a `ToString`, an exception message or an address. Logs carry the name of the call and the status number only, and domain names are not logged. The text Name.am sends is never read to classify an answer, and never returned or logged.

### DNS

The zone is read from the `records` of the domain list and written back with `action: CREATE` on every record. Records are found by type, host and value; the host keeps no registrar side id. A record of a type the host has no value for (for example CAA) is not listed but is written back untouched. A zone with a record the plugin cannot read, or a domain entry with no `records` member, is never rewritten: the call throws, because the write would drop records. Adding a record that is already there and deleting one that is gone are already applied.

## Differences from the built in provider of the host

These are the behaviour changes of the move. The same list is in `CHANGELOG.md`.

1. **Account and address.** The settings come with every call. The `NameAm` configuration section, its startup validation and the process wide token store are gone; the token is kept in the plugin store of the host (see above). Plain `http` addresses and addresses with embedded login are refused.
2. **Refusals are reasons, not error codes.** An account that is not configured or is rejected is `AccessDenied` (the host returned `REGISTRAR_NOT_CONFIGURED`, answered a read with nothing, and threw for the availability check). Only the HTTP status tells the other causes apart: 402 is `InsufficientFunds`, 409 is `DomainUnavailable` (`TransferNotAllowed` for a transfer), 401 and 403 are `AccessDenied`, and only 400 and 422 are `Other`. A 404, 405, 410 or 415 on a purchase or on the sign in is a wrong route, not a refusal, and throws. The host also read the wording of an error object that Name.am sends with status 200, to tell "insufficient balance" and "name taken" from other refusals. The plugin does not read that text, so those two cases are now `Other`: the distinction is lost on purpose, because the wording is not a contract.
3. **Unknown outcomes throw.** A server error, a timeout, a status 408 or 429, a body that is not JSON, and a purchase answer that lists nothing used to become a failed result (`REGISTRAR_ORDER_UPSTREAM_FAILED`); they now throw, so the host retries instead of refusing an order that may have been placed. A 408 or 429 from Name.am is no longer counted as a refusal. Every call runs under one deadline on the clock of the plugin, an answer above 8 MiB (announced or read) is not read to the end, and an answer that did not come from the address that was called, for example after a redirect, is refused.
4. **No retry layer.** The resilience profile of the host (retried GET and PUT, its own timeouts) is gone. The transport of the host has no retry rule and owns the timeouts.
5. **Register.** The domain list is read before the purchase, not only after a refusal. A new registration answers no expiry (the host computed now plus the years from its clock). All nameservers are sent (the host sent the first two). A term below one year is refused. A name without a suffix is `TldNotSupported`. WHOIS privacy is set after the purchase, where the host provider dropped it.
6. **Transfer.** A blank authorization code is `EppCodeInvalid` without a request. A transfer that is under way or complete is already applied.
7. **Renew.** The domain list is read first: a name the account does not hold is not found, and a renewal that is already in the expiry is already applied. The host had neither. A refused renewal still never turns into a success.
8. **Pending domains.** `CheckDomainActiveAsync` answers an order that keeps polling or a live one, and not found for a name the account does not list. The host answered failed results (`REGISTRAR_DOMAIN_NOT_ACTIVE`, `REGISTRAR_DOMAIN_NOT_FOUND`). A live domain without a readable expiry answers none; the host invented now plus one year.
9. **Automatic renewal.** `SetAutoRenewAsync` sends `autoRenew` with one change of the domain. The host logged a line and answered success without changing anything.
10. **E-mail forwarding and the DNS management switch.** Not implemented, so not supported. The host answered success without doing anything.
11. **Nameservers, lock, privacy.** An unknown domain is not found (a 404 on the change). An empty nameserver list, or a blank nameserver, is refused without a request.
12. **Authorization code.** A domain with no code is refused (the host returned nothing); an unknown domain is not found.
13. **Contacts.** Setting a contact refuses an incomplete one without a request (the host checked only orders). Reading a contact of a domain with no contact block is not found.
14. **DNS.** Records are found by type, host and value, not by host and type (update) or by position (delete). Record types the host has no value for are kept on write; the host dropped them. A zone that cannot be read is not rewritten. A record without a type or content is unreadable (the host defaulted the type to `A`). An incomplete record is refused. Add and delete are idempotent.
15. **Prices.** The top level domain is lower case without a leading dot. A plan whose term cannot be read is skipped (the host assumed one year). A term with two different prices is left out. A product with no usable price is not listed. An answer that is not a list throws (the host answered an empty list).
16. **WHOIS.** A domain without a creation or expiry date throws (the host answered the minimum and maximum dates).
17. **Availability.** An answer that is neither a list nor a map of entries throws (the host answered "not available").
18. **Lists.** A domain list that is not in the documented shape throws (the host read it as an empty list). A list that does not end within 500 pages throws (`ListNeverEnds`).
19. **Connection test.** It reports not configured, authentication failed or unreachable. The host probe only signed in and threw.
20. **Logs and printing.** The host logged domain names, years and statuses. The plugin logs the call and the status number only. The contact and login wire records now print masked; the host's contact record printed everything.

## Removing the built in provider from the host

The host has dropped its own Name.am provider: its code, settings, admin pages and tests are gone, and a TLD or domain names its registrar by plugin id, matched without regard to letter case, so rows written for the module `NameAm` keep working. [docs/host-removal.md](docs/host-removal.md) records what was removed.

## Brand assets

The Name.am name and logo belong to their owner and are used here only to identify the integration, unaltered. `assets/icon.png` is the square favicon mark of name.am, the 192 by 192 `https://name.am/favicon/android-icon-192x192.png` linked from the head of `https://name.am`, unaltered. The full wordmark is not the icon: it is wide and a square slot shrinks it to a few pixels. The cover and the screenshots in `screenshots/` show the official wordmark `https://name.am/img/logo.svg` on a white panel (the wordmark is dark), with their editable sources in `design/`. They are 1600 by 1000 pixels, and `PluginListingTests` pins that size.

## Security

- The API key, the password, the token, the authorization code and the contact are never written to a log, a result, an exception message, a `ToString` or an address.
- The text of Name.am is never read to decide an outcome, and never returned or logged. Only the HTTP status (402, 409, 401, 403) and the shape of an answer decide.
- A request that fails before any answer, or while the body is read, is rethrown as a `NameAmUnavailableException` with a fixed phrase. The exception of the transport, which can carry the address that was called, is not kept as an inner exception, so no host name or domain leaves the plugin in an exception, a result or a log.
- The password is sent only to an `https` address without embedded login, and only in the body of the sign in. An API key is sent only to such an address too, and only as the bearer of a request.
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
assets/icon.png                                the plugin icon named by "icon" in plugin.json
screenshots/nameam-cover.webp                  the cover image the marketplace shows, shipped in the package
design/                                        the editable SVG sources of the cover and the screenshots (not packaged)
scripts/package.sh                             stages the folder that is signed and zipped
rules/                                         the house rules, read them before a change
docs/                                          notes for the maintainers, such as the host removal list
.github/workflows/                             ci.yml and release.yml
```

Dependencies point inward only. See [CONTRIBUTING.md](CONTRIBUTING.md) and [rules/README.md](rules/README.md).

## Signing and release

1. Bump `version` in `plugin.json` and `Version` in the project (a test fails when they differ) and add a `CHANGELOG.md` section headed `## [X.Y.Z]` with at least 10 characters of notes.
2. Merge, then push a tag `v<version>` that equals the manifest version.
3. `release.yml` builds and tests without any secret, then a job in the protected `release` environment signs the staged folder and attaches the signed zip and its checksum to a GitHub release. The `publish` job uploads that zip to the plugin marketplace under the plugin id `nameam`.

The signing tool is checked out from the public Hostpanel repository at the commit held in the repository variable `HOSTPANEL_SIGNER_REF`. One-time setup of the repository: the `release` environment (restricted to `v*` tags, with a reviewer), its secrets `PLUGIN_SIGNING_KEY`, `PLUGIN_SIGNING_KEY_ID` and `HOSTPANEL_PLUGINS_API_KEY`, and the variables `HOSTPANEL_SIGNER_REF` and `HOSTPANEL_PLUGINS_API_URL`. The private key is never committed.

## Licence

GNU Affero General Public License v3.0 or any later version (`AGPL-3.0-or-later`), the same licence as Hostpanel. See [LICENSE](LICENSE) and [NOTICE](NOTICE).
