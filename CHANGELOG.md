# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.5.0]

### Added

- The plugin implements `IRegistrarBalancePlugin` and lists the capability `registrarBalance`. `GetBalanceAsync` reads `balance` and `currency` from `GET /client/user`, the profile of the account. A profile without a balance of zero or more, or without a three letter currency, throws a `NameAmUnexpectedReplyException` of the new kind `UnreadableBalance` and reports nothing, so a guess is never read by the host as money to spend. A rejected credential is answered as access denied.

### Changed

- Built on `Hostpanel.Sdk` 3.19.0, pinned as `[3.19.0]`, and `plugin.json` carries `sdkPackageVersion` 3.19.0. `minHostVersion` is now 0.12.0, the first Hostpanel that ships that SDK.
- `docs/host-removal.md` and the README now say that the host has removed its built in Name.am provider, and that a stored module `NameAm` is matched to the plugin id `nameam` without regard to letter case.

### Decided

- Child nameservers, e-mail forwarding and a DNS management switch are not implemented: the public documentation of Name.am has no call for them. Hosting and SSL cart items are a different plugin type and stay out of this registrar plugin. A balance is not read before a purchase, because the price of the check answer states no currency; a purchase with too little balance is already answered as `InsufficientFunds`.

## [1.4.3]

### Fixed

- The domain list no longer gives a name its suffix twice. Name.am sends the full name in `domain` and repeats the suffix in `tld`, so `artstone.am` was listed as `artstone.am.am`, the host could not match it to its own domain and an import would have stored the wrong name. The suffix is joined on only when `domain` carries a single label.

## [1.4.2]

### Fixed

- `minHostVersion` is now 0.10.0, the first Hostpanel that ships SDK 3.16.0, which the plugin is built on. An older host cannot load the package, and the marketplace refused 1.4.1 for asking for less.

## [1.4.1]

### Fixed

- The plugin icon is the square Name.am favicon mark (`assets/icon.png`, 192 by 192) instead of the wide wordmark, which the host and the marketplace showed as a tiny strip. `PluginManifestTests` pins a square PNG.

## [1.4.0]

### Added

- The plugin accepts an API key as the credential, as an alternative to the e-mail and password of the account. A credential that starts with `nk_live_` is a key of Name.am (Settings, API Keys in the account): it is sent as the bearer of every request as it stands, with no sign in and no stored token, and the e-mail is not needed. The SDK allows each connection role once, so the key and the password share the `password` setting, which is now labelled "API key or account password" in English, Russian and Armenian, and `email` is no longer required. A key Name.am rejects is answered as access denied on a read as on a change. The connection test of a key reads `GET /client/user`.
- The plugin implements `IPluginStatus`: the Integrations page shows whether Name.am accepts the saved settings and whether a key or a password was used, and Test Connection works. The detail never carries a credential, an account or a word of Name.am.
- `SetAutoRenewAsync` sets `autoRenew` with `PUT /client/domains/{name}` instead of answering not supported.
- A registration that asks for WHOIS privacy buys the domain and then turns the privacy on with one change of the domain, instead of being refused. When Name.am does not take that change, for example while the new domain is still pending, the call throws a `NameAmUnexpectedReplyException` of the new kind `SettingsNotApplied`, because the domain is bought and the host creates no row for a refusal. The host repeats the call, which finds the domain, buys nothing and sets the privacy, and answers already applied.
- The administrative, technical and billing contacts the host gives are sent on a registration, a transfer and a contact change, each in the block Name.am documents for the role. A role without a contact takes the registrant, as before. A role contact that is not complete is refused as `ContactInvalid` before anything is sent.
- The plugin implements `IRegistrarDnssecPlugin` and lists the capability `registrarDnssec`. The records are read from the `dnsSec` member of the domain list and written with `PUT /client/domains/{name}`; an empty set turns DNSSEC off. A record that cannot be read throws, because a record left out would read as DNSSEC being off. The documentation of Name.am shows numbers in the answer and empty texts in the request example, so the numbers are sent as numbers; see the open questions in #16.
- The availability check reads the map keyed by the name that the documentation of Name.am shows, as well as the list it read before, and reports the reason `InvalidName` for a name Name.am calls not valid and `Premium` for an available premium name, which is reported as not available and without a price, because the answer states no currency for it.

### Changed

- A registration does not switch on the automatic renewal of Name.am, whatever the host asks for. The host renews its domains itself, from the renewal invoice it raises, so a renewal by Name.am as well would charge twice. Only `SetAutoRenewAsync` changes that switch.
- The detail of the status report is now a locale key (`status.*`) that `plugin.json` defines in English, Russian and Armenian, so the Integrations page words it in the language of the admin. It was an English sentence.
- The availability check reads an entry of the map form that has no `domain` member for the name it is keyed by.
- Built on `Hostpanel.Sdk` 3.16.0, pinned as `[3.16.0]`, and `plugin.json` carries `sdkPackageVersion` 3.16.0 as the build of the SDK stamps it. No member added after 3.11.0 is used, so `minHostVersion` stays 0.8.0, but a host older than SDK 3.16.0 refuses the plugin by the stamp.
- A transfer that asks for WHOIS privacy is still refused as `Other` with nothing sent: a transfer takes days and the domain is not in the account to change until it ends, so the switch cannot be set after the purchase. The refusal and the reason are now documented in the README.
- A registration or a transfer that carries extended attributes is still refused as `Other` with nothing sent. The public documentation shows no field for them on the cart item or on the domain change, and whether `.am` needs any is an open question for Name.am (#16).
- A read that Name.am answers with 401 or 403 is now answered as access denied. It threw before, as an answer that settles nothing.

### Removed

- The `test_mode` setting, its connection role and the `testmode=1` parameter. The documentation of Name.am shows no test mode, no sandbox and no such parameter, so the promise that no real domain is bought could not be kept. **A value saved for the setting is ignored and every request is now real: a registration, a transfer or a renewal buys the domain and charges the account, even where test mode was saved as on.** A registration now always asks the host to poll until the domain is active.

## [1.3.0]

### Added

- The plugin implements `IRegistrarDomainListPlugin` and lists the capability `registrarDomainList`. `ListDomainsAsync` reads one page of `GET /client/domains` per call and answers the domain names with their expiry dates. The cursor is the number of the next page, and the last page has none. A cursor that is not a positive whole number is refused as `Other`. The lookup of a single domain reads the list through the same call. A page with an entry that has no name or an invalid one throws instead of leaving the entry out, so a domain is never missing from the list unseen.

### Changed

- A registration, a transfer or a contact change that carries extended attributes is refused as `Other` with nothing sent. No field of Name.am that carries them is known, and ordering without them would register a domain without what the registry asked for. Verify against the vendor docs whether the cart item or the domain update takes registry attributes; when they are known they are sent instead of refused.
- A registration, a transfer or a contact change whose administrative, technical or billing contact differs from the registrant is refused as `Other` with nothing sent, because Name.am support for the roles is unverified and only the registrant would be sent.
- `minHostVersion` is now 0.8.0, because the plugin reads members that SDK 3.11.0 added.

## [1.2.0]

### Changed

- The plugin is built on `Hostpanel.Sdk` 3.11.0, pinned to exactly that version. The settings in `plugin.json` now declare their `connectionRole`: `email` is the account name, `password` the API key, `api_url` the API address and `test_mode` the test mode, so the host builds the connection from the saved settings by role and not by the name of the setting. A test pins the roles. `minHostVersion` is unchanged: the roles only add information, so the plugin keeps loading on every host it loaded on before.

## [1.1.0]

### Added

- Names are normalized in one place: lower case, every label converted to its ASCII form (the Armenian `.հայ` zone becomes `xn--y9a3aq`) and checked against the label rules. Check, register, transfer, renew and every change use that form, and the domain list is compared in it, so a name Name.am lists in its own script is found. Verify against the vendor docs whether Name.am wants the script or the ASCII form.
- Tests for the readers of the product list, the sign in and the JSON helpers, for the name rules, for the refused choices and for two operations that renew the token at once.

### Changed

- A registration or a transfer that asks for WHOIS privacy is refused as `Other` with nothing sent. The choice was dropped before without a word. Verify against the vendor docs which cart item field carries it. A registration that asks for automatic renewal is not refused: Name.am has none, and the host renews the domain by itself with its own renewals.
- A renewal where the host holds an expiry and Name.am lists the domain without one is refused as `Other` and nothing is bought. It used to throw `DomainShowsNoExpiry`, so the host retried for ever. A host that holds no expiry still renews at once. The kind `DomainShowsNoExpiry` is removed.
- The plugin uses the contact type of the SDK. `NameAmContact` and its mapper are removed; only the check of what Name.am requires of a registrant stays.
- Built on `Hostpanel.Sdk` 3.10.0, pinned as `[3.10.0]`. The plugin uses no member added after 3.7.0, so `minHostVersion` is unchanged.
- Two operations that find the token rejected at the same moment may each sign in. This is accepted and documented, and a test pins it.
- `docs/host-removal.md` was checked against the host: its Name.am provider is still in place, so the list stands.
- The access token of Name.am is kept in the plugin data store of the host (`IPluginStore`, taken by the constructor) under a key that carries a digest of the address, the account and the test mode. An operation resumes on the kept token and signs in only when none is kept, so the host no longer signs in for every operation. A request answered with 401 renews the token once and is sent again; the connection test always signs in; a rejected account drops the kept token. The plugin still keeps no state in memory.
- The plugin reads the same settings keys the host provider stored (`email`, `password`, `api_url`, `test_mode`) and addresses a domain by its name only, so domains registered through the host provider keep working whatever registrar reference the host stored for them. Tests pin both.

## [1.0.1]

### Changed

- Built on `Hostpanel.Sdk` 3.7.0, pinned as `[3.7.0]`.
- The mask printed in place of a secret is `SecretMask.Text` of the SDK. The local `NameAmMask` is deleted.
- The call to Name.am uses `PluginHttp` of the SDK for the send, the bounded read of the body and the check of the final host, instead of a hand written read, host check and deadline. A refused or dropped connection arrives as a `PluginHttpException` with the `Transport` fault, which is mapped to the plugin's own errors in one place. The deadline still covers the whole call.
- The tests run `PluginHttpContract.AssertRedirectIsNotFollowedAsync` on the transport.
- The README states that a renewal throws `DomainShowsNoExpiry` when Name.am lists no expiry for a domain the host holds one for, and that the host transport must not follow redirects, because the plugin can only reject an answer after one.

## [1.0.0]

First release as a separate plugin, moved out of the Hostpanel host.

### Added

- The Name.am registrar through `IRegistrarOperationsPlugin` and `IRegistrarWhoisPlugin` of `Hostpanel.Sdk` 3.6.0, with the capabilities `registrarOperations` and `registrarWhois`: availability, registration, incoming transfer, renewal, the check on a pending order, the authorization code, outgoing transfer preparation, nameservers, WHOIS privacy, the registrar lock, the registrant contact, DNS records, the price list, the WHOIS lookup and the connection test. Cancelling a transfer and automatic renewal answer not supported.
- Every request goes out through the transport of the host. The plugin keeps no state between calls and signs in once per operation.
- A repeat after a lost answer is a success: register and transfer ask the domain list first, a renewal compares the listed expiry with the expiry the host held, and every change sets the wanted state.
- The settings `email`, `password`, `api_url` and `test_mode`, the keys the host already stores for Name.am, with English, Russian and Armenian texts.
- Tests against a stand-in Name.am at the HTTP boundary, including the `RegistrarContract` checks of the SDK, and an architecture test for the layers.
- Marketplace listing: tags in `plugin.json`, the official Name.am logo as the icon, a cover and three screenshots of 1600 by 1000 pixels in `screenshots/`, with their sources in `design/`. `PluginListingTests` pins the tags and the images.
- A signed release workflow with the key held in a protected environment.

### Changed

Differences from the built in provider of the host:

- The settings arrive with each call. The `NameAm` configuration section, its startup check and the process wide token store are gone. Only `https` addresses without embedded login are accepted.
- Refusals are reasons: an account that is missing or rejected, or a right Name.am refuses (401, 403), is `AccessDenied`. Only the HTTP status tells the other causes apart: 402 is `InsufficientFunds`, 409 is `DomainUnavailable` (`TransferNotAllowed` for a transfer) and only 400 and 422 are `Other`. A 404, 405, 410 or 415 on a purchase or on the sign in is a wrong route and throws. The host returned error codes, and it also read the wording of an error object sent with status 200 to tell "insufficient balance" and "name taken" apart. The plugin never reads that text, so those two cases are now `Other`: the distinction is lost on purpose.
- A result that is not known throws a typed failure with a fixed phrase and no cause: a server error, a timeout, a 408 or 429, a wrong route, a body that is not JSON, an answer above 8 MiB or from another address, and a purchase answer that lists nothing. The host turned these into failed results. Every call runs under one deadline on an injected clock.
- The retry layer and timeouts of the host for this registrar are gone; the transport of the host has no retry rule.
- Register and transfer ask the domain list before buying, not only after a refusal. A new registration answers no expiry (the host computed now plus the years). All nameservers are sent. A term below one year, a name without a suffix, a blank authorization code and an incomplete contact are refused without a request.
- A renewal reads the domain list first: a name the account does not hold is not found, and a renewal already in the listed expiry is already applied, also after a refusal that may follow an earlier attempt. A renewal sent without the expiry the host held buys again on a repeat.
- `CheckDomainActiveAsync` answers an order that keeps polling or a live one, and not found for an unlisted name. A live domain with no readable expiry answers none (the host invented now plus one year).
- Automatic renewal, e-mail forwarding and the DNS management switch are not supported. The host answered success without doing anything.
- An unknown domain is not found for nameservers, lock, privacy and the authorization code. An empty or blank nameserver list is refused. A domain with no code is refused. Setting an incomplete contact is refused.
- DNS records are found by type, host and value. Record types the host has no value for are written back untouched, an unreadable zone is never rewritten, an incomplete record is refused, and adding an existing record or deleting a missing one is already applied.
- Prices: the top level domain is lower case without a dot, a plan whose term cannot be read is skipped, a term with two different prices is left out, a product with no usable price is not listed, and an answer that is not a list throws.
- A WHOIS answer for a domain without dates, an availability answer that is not a list and a domain list that is not in the documented shape throw. The host answered invented dates, "not available" and "no such domain".
- The connection test answers not configured, authentication failed or unreachable.
- Logs carry the call and the status number only, no domain names. The contact and login records print masked.
