# Naming

> **Required:** every member documented, every block braced, every change tested.
> [code-style.md](code-style.md) for style, [plugin.md](plugin.md) for the layout.

## C#

- **PascalCase** for types, members, constants and enum values. Private fields are `_camelCase`;
  constants and static readonly fields are PascalCase.
- **Project, namespace and folder** `Innovayse.Hostpanel.Plugins.<Name>`, the namespace equal to
  the folder. Tests are `Innovayse.Hostpanel.Plugins.<Name>.Tests`.
- **Assembly name** `Innovayse.Hostpanel.Plugins.<Name>`, the same as the project and the namespace.
- **Types** are named for the vendor concept, prefixed with the plugin name where a bare name
  would be ambiguous (`<Name>Currencies`, `<Name>ApiClient`). The entry point is
  `<Name>RegistrarPlugin`.
- **Wire types** (the records that mirror a vendor's JSON) are `*Wire` records in `Infrastructure/Wire/`.
  They never leave Infrastructure: the API client maps them to Domain types.
- **Ports** are `I<Name>Api` and the like, in `Application/Interfaces/`.
- **No `*Request` or `*Response` suffix** on a type that is not a vendor wire shape.
- **Tests** are `Method_Scenario_Expectation`.

## The plugin id and the settings

- The plugin id in `plugin.json` is lower case letters, digits and single hyphens, and never
  changes once released: operators' stored settings are keyed by it.
- Setting keys in `plugin.json` are never renamed in a release. The host maps them to the
  `RegistrarConnection` it hands over, so the plugin reads no setting itself, except for its status, which carries no
  connection (`CloudflareSettings`).

## JSON

Cloudflare's wire names are snake_case (`domain_name`, `auto_renew`, `result_info`). A `*Wire` record names its
members in PascalCase and gives each one its vendor name with `[property: JsonPropertyName("...")]`; the one
serializer setup in `CloudflareJson` keeps the default options, so no naming policy guesses a name. A member that may
be left out of a body also says so (`JsonIgnore` when writing null). Names are matched case sensitively.

## Values are never renamed

A renamed C# identifier must not change a stored or transmitted value (an enum is written by
name or by an explicit number, never by an accident of declaration order).
