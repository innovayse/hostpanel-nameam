# Removing the built in Name.am provider from the host

Done. Hostpanel no longer carries a Name.am provider: the integration code, its settings and catalogue entry, the admin
pages and the tests were removed from the host, and no source of the host names Name.am any more (only its changelog and
the architecture test that forbids vendor names). The host selects a registrar by plugin id, so this plugin takes the
place of the built in provider.

- **Rows keep working.** A TLD and a domain name their registrar by plugin id, and a stored value is matched to a plugin id
  without regard to letter case, so the module `NameAm` written by an older version resolves to the plugin `nameam` with no
  rewrite. The id of this plugin stays `nameam`; `PluginManifestTests` pins it.
- **Settings keep their keys.** The plugin reads `email`, `password` and `api_url` under `integration:nameam:*`. The
  `test_mode` key is ignored since 1.4.0 (see the changelog).
- **Stored domains need no migration.** The plugin addresses a domain by its name and never reads the registrar reference.
- **Token.** The plugin keeps its own session token in the plugin data store of the host.
