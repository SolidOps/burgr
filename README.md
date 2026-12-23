<div align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="logo-dark.png" />
    <img src="logo-light.png" alt="Burgr" width="400" />
  </picture>
  <br/><br/>

  [![Build](https://github.com/SolidOps/burgr/actions/workflows/build_publish.yml/badge.svg)](https://github.com/SolidOps/burgr/actions/workflows/build_publish.yml)
  [![NuGet](https://img.shields.io/nuget/v/Burgr.svg)](https://www.nuget.org/packages/Burgr)
  [![License](https://img.shields.io/github/license/SolidOps/burgr)](LICENSE)

  [**Website**](https://solidops.com/burgr) · [**Documentation**](#yaml-spec-reference) · [**Quick start**](#quick-start) · [**Samples**](#samples) · [**Issues**](https://github.com/SolidOps/burgr/issues)
</div>

---

## What is burgr?

**burgr** is a deterministic, model-driven code generator for `dotnet`. You describe your domain once in a small YAML model; burgr hydrates a set of templates into the C#, TypeScript, SQL or PlantUML you would otherwise write by hand. Same model + same templates = same output, on every machine (proved on every push by a golden-files test). Change the model, run again, done.

```bash
# 1. describe your domain
cat specs/aggregate_roots.yaml

# 2. run burgr
dotnet burgr specs/

# 3. find the generated files next to your source code
```

> **YAML specs** → model parsing → template expansion → **generated source files**

Each stage is pluggable: bring your own model parser, template engine or code generators via `Burgr.Core`. The generated language is irrelevant, templates are text: they already produce C#, TypeScript, SQL and PlantUML.

### What it is for

- **Consistency and speed.** The structural code (entities, DTOs, persistence, API, client) is written once, in templates, and stays identical across every entity and project. No copy-paste drift, nothing to review in the generated files.
- **A model as the source of truth.** The YAML model is small, readable and validatable, and can produce several outputs from one description: code, database schema, diagrams.
- **Your own conventions.** Template sets are plain packages: use the public ones ([Mini and Onion](#template-sources)) or write your own for your architecture, even in another language.
- **Or just a head start.** [`--scaffold`](#scaffolding-write-once-then-own-the-code) writes the same code once, under plain names, for you to own and edit: no generated files in the repository.
- **AI coding agents.** A *Model-Driven Harness*: the AI writes the model, a deterministic generator writes the code, the tests decide. This is one use of burgr, not a requirement: nothing in the tool needs an AI, and the harness is opt-in.

### With an AI agent: the harness

*Harness engineering* frames an AI coding agent with everything around it: context, tools, permissions and deterministic feedback loops. A rule that is *enforced* holds; a rule that is only *asked* drifts. A deterministic generator fits at the center of such a harness:

- the AI writes the YAML model, plus the code of the extension points the template set provides;
- burgr writes the rest, with no tokens spent;
- the harness shipped with the template set tells the AI where it may write, what it must neither edit nor read (the generated files, enforced by a hook) and how to test. `dotnet burgr specs/ --harness=.` installs it, never overwriting a file.

#### What it saves, measured

Same tasks, same prompts, Claude Sonnet 5.5 through headless Claude Code, 5 runs per case, judged by a hidden acceptance suite. Protocol and scripts: [SolidOps/burgr-benchmarks](https://github.com/SolidOps/burgr-benchmarks).

| Task | Cost | Output tokens |
|---|---|---|
| Create a simple / a complex project | −31 % / −37 % | −51 % / −63 % |
| Evolve a complex project | −47 % | −54 % |
| Small fix, question about the code | +12 % / +18 % | 0 % / −9 % |

Read these with their caveats: input tokens go *up* when creating (more turns, almost all cached), the first build of the complex case is never green with burgr, small tasks cost a little more (the harness has an entry cost), and the share of generable code decides the gain: hand-written business logic costs the same either way. Costs are Claude Code's estimates.

---

## Installation

```sh
dotnet tool install --global Burgr
```
---

## Quick start

burgr's default template set, **Mini**, generates an ASP.NET Core Minimal API with EF Core
in one project, from public packages only.

> **Just looking?** In an empty folder, `dotnet burgr specs/ --harness=.` first writes a
> starter project (a library of authors and books, taken from the
> [Mini API sample](src/Samples/3.%20Mini%20API)): the model in `specs/`, and the project
> file, `Program.cs` and one extension point in `src/Library/`. Then it generates the code,
> and `dotnet run --project src/Library` serves the API, with Swagger UI on
> <http://localhost:5000/swagger>.
> burgr writes the
> starter only when the specs directory is missing or empty, and never overwrites a file.

**1. Create the project the code is generated into:**

```sh
dotnet new web -o src/Todo
dotnet add src/Todo package Microsoft.EntityFrameworkCore.Sqlite
```

**2. Create a specs directory with a `burgr.json`:**

```json
{
  "ProjectName": "Todo",
  "NamespaceName": "MyApp",
  "BuildingDirectory": "../src/"
}
```

**3. Add a YAML model file:**

```yaml
# specs/aggregate_roots.yaml
burgr-model-version: 1.0.0

aggregate_roots:
  task:
    properties:
      title:
        is_unique: true
        field_size: 100
      due_date: datetime
      status: $task_status
    api:
      query:
      get:
      add:
      update:
      remove:

enums:
  task_status:
    values:
      Todo: 0
      InProgress: 1
      Done: 2
```

**4. Run the generator, and install the AI harness of the template set:**

```sh
dotnet burgr specs/ --harness=.
```

burgr writes `src/Todo/{Domain,Contracts,Infrastructure,Api}/*.g.cs`, and copies
`AGENTS.md`, `CLAUDE.md` and a Claude Code hook that keeps AI agents out of the generated
files (existing files are never overwritten).

> Options are written `--name=value`. The older `/name:value` form still works, except
> in Git Bash on Windows, which rewrites it into a Windows path: burgr then refuses the
> argument and says so.

**5. Wire it in `src/Todo/Program.cs`:**

```csharp
using Microsoft.EntityFrameworkCore;
using MyApp.Todo.Api;
using MyApp.Todo.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddDbContext<TodoDbContext>(options => options.UseSqlite("Data Source=todo.db"));

var app = builder.Build();
using (var scope = app.Services.CreateScope())
{
    scope.ServiceProvider.GetRequiredService<TodoDbContext>().Database.EnsureCreated();
}
app.MapTodoEndpoints();
app.Run();
```

`dotnet run --project src/Todo`, and `/tasks` answers. Change the model, run burgr again,
the generated files follow. `AGENTS.md` lists what the Mini set supports, what it
generates and its extension points; a model using anything else is refused with the name
of the feature. The [Mini API sample](src/Samples/3.%20Mini%20API) adds tests.

The code generated from the Mini set is yours: its templates are under
[MIT-0](src/Templates/Mini/LICENSE), which requires no attribution.

### Scaffolding: write once, then own the code

```sh
dotnet burgr specs/ --scaffold              # write the files that do not exist yet
dotnet burgr specs/ --scaffold --rewrite    # also bring untouched ones up to date
dotnet burgr specs/ --scaffold --reset      # delete untouched ones, to start over
```

By default the generated files belong to burgr: rewritten at each run, never edited.
`--scaffold` writes the same code as a starting point that belongs to your project, for a
repository that must hold no code marked as generated, or for code you mean to take over by
hand:

- files take their plain name (`TodoModel.cs`, not `TodoModel.g.cs`; framework files lose
  `.f` too), whatever `burgr.json` says, and carry no region marker comments nor
  `// VALIDATION RULE - …` lines, nor what a template puts in `#region to remove if
  SCAFFOLD` (a header saying that the file is generated, for instance);
- an existing file is never deleted without `--reset`, nor rewritten without `--rewrite`:
  it is listed as skipped. After a model change, a new run writes only the new files (a new
  entity's per-model files, for instance); what changes in an existing one (a `DbSet` in
  the `DbContext`) is yours to add;
- `burgr.output`, written next to `burgr.json`, lists the files scaffolding wrote (relative
  to `BuildingDirectory`) with the SHA-256 of what it wrote. An entry stays while its file
  exists, even when a run's `Templates` do not produce it. Commit it: it is how `--rewrite`
  tells burgr's files from yours, on any machine;
- `--rewrite` rewrites the files of `burgr.output` still as burgr wrote them, so that they
  follow the templates; one edited by hand is skipped and listed. `--rewrite=force`
  rewrites those too. A file absent from `burgr.output` (written by hand, or scaffolded
  before it existed) is never rewritten. `--rewrite` without `--scaffold` is refused;
- `--reset` deletes the files of `burgr.output` still as burgr wrote them, then the folders
  left empty under `BuildingDirectory`, and writes nothing: it reads neither models nor
  templates. One edited by hand is kept and listed, with its entry; `--reset=force` deletes
  those too. `burgr.output` goes once it lists no file. A file absent from it is never
  deleted. `--reset` without `--scaffold`, or with `--rewrite`, is refused;
- in a C# file, the code between `#region Custom NAME` and `#endregion Custom NAME` is
  yours: `--rewrite` takes the rest of the file from the templates and keeps the body of each
  region, found by its name, and only an edit outside of these regions makes it skip the
  file. A region the templates no longer write (a rule removed from the model) makes
  `--rewrite` skip the file, naming the region; `--rewrite=force` keeps it at the end of the
  file, where the build breaks until you move or delete it. A file whose regions you filled
  is kept by `--reset`. See [Custom regions](#custom-regions);
- a hand-written part of a partial class named after its generated part
  (`UMDbContext.cs` next to `UMDbContext.g.cs`) blocks it: rename it before scaffolding;
- two templates whose files would get the same plain name are refused;
- `--harness` is refused with it: the harness guards generated files, and there are none.

To scaffold into an existing repository, `OverrideDestination` in `burgr.json` sends each
layer into the folder of its existing project, and burgr writes no project file in a folder
that already holds one: see [Configuration](#configuration--burgrjson).

---

## YAML spec reference

All YAML spec files start with:

```yaml
burgr-model-version: 1.0.0
```

A specs directory can mix any of the file types below. Directories are scanned recursively — no extra configuration needed.

A model file may name the **area** of its module, right after the version line:

```yaml
burgr-model-version: 1.0.0
area: timed_production
```

The area is a subfolder of the module, written by the [area tokens](#module-tokens) where the
templates use them. It is one per module: the files of a module that declare one declare the
same.

### Type system

| Syntax | Meaning |
|---|---|
| `text` / `string` | String |
| `int`, `double`, `decimal` | Numeric |
| `bool` | Boolean |
| `datetime` | Date/time |
| `timespan` | Time of day / duration (`TimeSpan`) |
| `guid` | GUID / UUID |
| `type?` | Nullable |
| `type[]` | Array / collection |
| `->entity[]` | Navigation property (loaded from DB) |
| `$enum_name` | Reference to an enum |
| `=type` | Calculated property (mapped on read, not persisted) |
| `-type` | Non-persisted property (derived at runtime) |

---

### `aggregate_roots.yaml`

Aggregate roots are the primary persistable entities. They support full CRUD APIs, events, rules, and UI components.

```yaml
aggregate_roots:

  user:
    properties:
      email:
        is_unique: true
        field_size: 50
      technical_user: bool
      user_rights: ->user_right[]   # navigation property
      rights: =string[]             # calculated, not persisted
    api:
      query:
      get:
      add:
        ownership_override_right: ManageUsers
      update:
        ownership_override_right: ManageUsers
    components:
      list:
      details:
        mandatory_right: ManageUsers
    rules:
      before_add:
        - create_local_user
    event_produced:
      add: UserAdded
```

**Property attributes**

| Attribute | Description |
|---|---|
| `is_unique` | Unique constraint |
| `field_size` | Max column length |
| `is_label` | Marks the display name field |
| `is_queryable` | Allows filtering via the query API |
| `is_private` | Not exposed in the API |
| `multiple_unique_constraint_with` | Composite unique key with the named field |
| `default_value` | SQL default of the column, written as it is by `_SQLDEFAULT_`: `0`, `N'A'`, `getdate()` |
| `is_disabled: true` | A column kept in the table but no longer used: left out of every `PROPERTY` loop, but one with `[DIS]` (the table). Refused when not nullable without `default_value`, on what is not a column (navigation, calculated, non-persisted, list), and with `is_label`, `is_unique`, `is_queryable`, `multiple_unique_constraint_with`, a `key`, or as the link of a navigation |
| `column_order: n` | Order of the property in every `PROPERTY` loop: by `column_order`, then the properties without it, in YAML order (a new column without it goes last). Only on a column, each value once per object |
| `enable_change_tracking` | Audits changes to this entity |

**Object attributes**

| Attribute | Description |
|---|---|
| `id_column_name` | Column name of the generated `Id` key |
| `key: [a, b]` | Composite key (see below) |
| `is_exposed: true` | Generates the object's DTOs (and those of what it references) without an API, e.g. for another module whose API references it |

**Composite key**

`key` lists two or more properties, in declaration order, that together identify the
row. The object then has no generated `Id`: its identity is `ComposedId`, the key values
joined by `|` (`"12|34"`), which is also what the API uses as id.

```yaml
aggregate_roots:
  category_product:
    key: [category, product]
    properties:
      category:
        type: category
        special_type: DBAlias
        db_column_name: id_category
      product:
        type: product
      position: int
```

Key properties must be persisted, non-nullable, and of a simple type, an enum or a
reference to an aggregate root. An object with a `key` must be an aggregate root, cannot
declare `id_column_name`, `is_unique` or `multiple_unique_constraint_with`, and cannot be
referenced by another object (that would need a multi-column foreign key). A parent can
still navigate to it (`->category_product[]`): the children are found by their own
reference to the parent.

**API access control**

| Attribute | Description |
|---|---|
| `is_anonymous: true` | No authentication required |
| `mandatory_right: RightName` | Caller must hold this right |
| `ownership_override_right: RightName` | Bypasses ownership check when caller holds this right |

**Component access control**

A component (`list`, `details`) takes one optional `mandatory_right: RightName`: the screens
of that component require it. Without it, the templates decide (typically: the user must be
logged in). See the `LISTCOMPONENT_RIGHT` conditions and the `_LISTRIGHT_` token below.

`event_produced` accepts a pipe-separated list (`add|update|remove`) or a map to custom event names.

**Descriptions from comments**

The comment at the end of a property or rule line is its description, given to the templates
by the `_DESCRIPTION_` token and the `DESCRIPTION` conditions:

```yaml
    properties:
      speed: int            # in thousands of km/h
      duration: =int        # travel time, in hours
    rules:
      before_add:
        - assert_route_is_ok  # from != to
```

A comment on a line of its own, or on an option line (`is_label: true # …`), describes
nothing. A rule listed at several moments is commented once, or with the same text each time.

---

### `entities.yaml`

Persistable, but not aggregate roots. Accessed through their parent aggregate — no top-level API of their own.

```yaml
entities:
  user_right:
    properties:
      user: user
      right: right
```

---

### `value_objects.yaml`

Immutable objects embedded inside aggregates. Not stored in their own table.

```yaml
value_objects:
  address:
    properties:
      street:
      city:
        is_label: true
      zip_code:
        field_size: 10
```

---

### `transients.yaml`

Data transfer objects used as inputs or outputs. Not persisted.

```yaml
transients:
  login_request:
    properties:
      login:
      password:
```

---

### `services.yaml`

Services group business-logic methods. Setting `api: true` generates REST endpoints.

```yaml
services:
  authentication:
    api_description:
      is_anonymous: true
    methods:
      login:
        inputs:
          request: login_request
      need_initial_password:
        result: bool
        inputs:
          email:
    dependencies:
      user:
      local_user:
```

---

### `enums.yaml`

Enums can live in a dedicated file or inline in any other spec file.

```yaml
enums:
  card_type:
    values:
      Player: 0
      Maintenance: 3
      Skill: 5
```

---

## Configuration — `burgr.json`

| Field | Description |
|---|---|
| `ProjectName` | Short identifier used in namespaces and file names |
| `NamespaceName` | Root C# namespace |
| `ModelParserEngineType` | Assembly-qualified model parser type |
| `TemplateParserEngineType` | Assembly-qualified template parser type |
| `BuildingDirectory` | Root output path, relative to the specs directory |
| `TemplateSpecDirectory` | Directory containing template `burgr.yaml` files (takes precedence over `TemplatePackage`) |
| `TemplatePackage` | Templates published as a NuGet package: `{ "Id": "...", "Version": "...", "Source": "..." }` — see [Template sources](#template-sources) |
| `IdentityKeysType` | Identity key type of every module generated by this file: `Guid` (default) or `long` |
| `ExternalModules` | Modules generated by *another* `burgr.json`: identity key type, the transients of that module this one references (anything else is an aggregate root), and the tables of its objects whose table is not the PascalCase plural, for `_SQLREFTABLE_`: `{ "Namespace.Module": { "IdentityKeysType": "long", "Transients": ["price"], "Tables": { "service_category": "ServiceCategories" } } }`. A referenced type is written `Namespace.Module.object`, as a property, a service input or a service result |
| `ForcedPrefix` | Table name prefix of every object, instead of the module's |
| `ZeroIsNoReference` | `true` when the default identifier (`0`) means "no reference", as in databases without foreign keys (PrestaShop). A template set can then write such a reference as is instead of `null`, and skip its existence check before an add or update (default `false`) |
| `Templates` | Ordered list of template names to apply |
| `Generators` | List of generator types to activate |
| `ModelMonitored` | `true` to watch files and regenerate automatically |
| `OverrideDestination` | Send template folders' output to a folder of your own, relative to `BuildingDirectory`: `"Api=Acme.Shop.Api;Domain=Acme.Shop.Domain"`. The key is the end of the template folder name, after a dot (`Api` for `Acme.Templates.Api`). Files go to `<folder>/<destination_suffix>`, without the module folder burgr inserts otherwise |
| `GeneratedFilePrefix`, `GeneratedFileSuffix` | Name of a generated file: `<prefix><name><suffix>.<ext>`, `""` and `.g` by default (`ProductEntity.g.cs`) |
| `FrameworkFileSuffix` | Suffix of the [framework files](#framework-files) of the template set, `.f` by default (`AggregateRoot.f.cs`); must differ from `GeneratedFileSuffix` |

### Identity keys

`IdentityKeysType` accepts `Guid` (default) or `long`; any other value stops generation.
With `long`, the database generates the key. API DTOs and the generated TypeScript client
always carry ids as strings.

burgr never loads another module's model, so a reference to a module generated by a
different `burgr.json` (`other_thing: Namespace.Module.thing`) takes its key type from
`ExternalModules`, `Guid` if the module is not listed.

### Template sources

Templates are read from the first of:

1. the `--templateSpecDirectory=<path>` command-line option (relative to the directory
   burgr is run from): `dotnet burgr specs/ --templateSpecDirectory=../my_templates`;
2. `TemplateSpecDirectory` in `burgr.json` (relative to the specs directory);
3. `TemplatePackage`: the package's `templates/` folder, taken from the NuGet global
   packages folder (`NUGET_PACKAGES` or `~/.nuget/packages`) when already restored,
   otherwise downloaded once into `%LOCALAPPDATA%/burgr/packages` from `Source` (a NuGet
   flat-container URL, `https://api.nuget.org/v3-flatcontainer/` by default);
4. none of them: the default set, the `Burgr.Templates.Mini` package at the version of
   burgr itself.

Two template sets are published with burgr, at its version, with their AI harness
(`dotnet burgr specs/ --harness=.` installs it, never overwriting a file):

| Package | Generates |
|---|---|
| `Burgr.Templates.Mini` (default) | One project: Minimal API, DTOs, EF Core `DbContext`, CRUD endpoints. No framework of its own. |
| `Burgr.Templates.Onion` | Domain, Application, Infrastructure, Api and Tests projects in onion architecture, plus a class diagram: entities, value objects, services, transients, rights, rules, factories, in-process events, synchronized navigations, paged queries, with a light framework generated as `*.f.cs`. Its `AGENTS.md` documents the model, the extension points and the framework contracts. |

```json
{
  "ProjectName": "Library",
  "NamespaceName": "Acme",
  "BuildingDirectory": "../src/",
  "TemplatePackage": { "Id": "Burgr.Templates.Onion", "Version": "1.10.0" }
}
```

A template set describes itself in a `burgr-templates.json` file at its root, every field
optional:

```json
{
  "MinimumBurgrVersion": "1.10.0",
  "Description": "ASP.NET Core Minimal API + EF Core in one project",
  "Templates": ["Domain", "Contracts", "Infrastructure", "Api"],
  "Generators": ["SolidOps.Burgr.Essential.Generators.Objects.ObjectGenerator, SolidOps.Burgr.Essential"],
  "SupportedFeatures": ["aggregate_roots", "enums", "references", "navigations", "calculated_properties"],
  "Dependencies": [{ "Id": "Microsoft.EntityFrameworkCore", "Version": "10.0.*" }],
  "Harness": "harness",
  "ProjectFile": "Project.csproj",
  "Tokens": { "ModuleNamespace": "_MODULE_NAMESPACE_", "Module": "_MODULE_", "ModuleSlug": "_MODULE_SLUG_" }
}
```

| Field | Effect |
|---|---|
| `MinimumBurgrVersion` | An older burgr refuses to generate instead of producing code that does not compile; local development builds (`0.0.0-dev`) skip the check. |
| `Templates`, `Generators` | Used when `burgr.json` does not list its own. Without either, burgr uses the four `Burgr.Essential` generators (enums, objects, services, rights). `ModelParserEngineType` and `TemplateParserEngineType` default to `Burgr.Essential`'s. |
| `SupportedFeatures` | burgr refuses a model using a feature missing from the list, and names it: `aggregate_roots`, `entities`, `value_objects`, `transients`, `events`, `services`, `enums`, `references`, `external_references`, `navigations`, `synchronized_navigations`, `calculated_properties`, `calculated_collections`, `non_persisted_properties`, `primitive_collections`, `composite_keys`, `composite_unique_constraints`, `rights`, `rules`, `factories`, `ui_components`. Without the field, nothing is checked. |
| `Dependencies` | Packages the generated code needs (informative). |
| `Harness` | Folder of the set copied by `--harness=<directory>` (instructions and hooks for AI agents). |
| `ProjectFile` | Project file written for a C# module that has none yet, the module namespace token standing for `<NamespaceName>.<module>`. Without it, burgr writes a plain `net10.0` class library. An existing project file is never touched. A template folder can declare its own, see [Project files](#project-files). |
| `Tokens` | Names of the [module tokens](#module-tokens) used by the set's templates. |
| `EnumType` | How burgr names an enum it writes itself, in a method parameter for instance: `<module namespace><Prefix><Name><Suffix>`. `{ "Prefix": ".Contracts.Enums.", "Suffix": "Enum" }` by default; Onion uses `{ "Prefix": ".Domain.", "Suffix": "" }`. |
| `SimpleTypeNames` | How burgr writes the C# type of a simple property (`_SIMPLE__TYPE_`, `_DEFAULT_VALUE_`): `FullName` (`System.String`, `default(System.Int32)`), by default, or `Keyword` (`string`, `default(int)`, `string?`). A type without a keyword keeps its full name, nullable or not (`System.DateTime`, `System.TimeSpan?`). |
| `NullableReferenceTypes` | `false` for C# projects without nullable reference types, where `string?` is a warning (CS8632): a nullable string is written `string`, its column stays nullable. Nullable value types keep their `?` (`int?`). `true` by default. |
| `SqlTypes` | SQL Server column types written by `_SQLTYPE_` in place of the defaults, by YAML type name, `enum` or `reference`: `{ "datetime": "DATETIME", "timespan": "TIME (7)", "string": "VARCHAR({size})", "reference": "INT" }`. `{size}` is the field size (`MAX` for `text`). |

Template sets published on NuGet carry the `burgr-templates` tag.

---

## Writing templates

A template set is a directory containing:

- **`burgr.yaml`** — maps logical names to source files and output destinations.
- **Source files** (`.cs`, `.ts`, `.tpl`, …) — code templates annotated with generation markers.

Generation is deterministic: the same model and templates give byte-identical files on
any machine and OS. Templates can use LF or CRLF line endings; generated files are always
written with CRLF. The CI regenerates the [samples](#samples) and a reference case
covering the template options (`src/Burgr.Essential.Tests/Reference`) from scratch, under
Linux and a Turkish culture, and compares them byte for byte with the expected files.

### Loop markers

```
#region foreach IDENTIFIER[filter1][filter2]
    ... repeated for each matching item ...
#endregion foreach IDENTIFIER
```

| Identifier | Iterates over |
|---|---|
| `MODEL` | All model types |
| `PROPERTY` | Properties of the current model |
| `DOMAIN_SERVICE` | Domain services |
| `ENUMTYPE` | Enum types |
| `SERVICE_METHOD_PARAMETER` | Parameters of the current service method |

Loops nest freely — a `PROPERTY` loop inside a `MODEL` loop repeats for every property of every model.

Outside `--scaffold`, each repetition is marked by a comment line naming the loop and its
item (`// Object [AG]`, `// Property Name`), and a validation rule by a
`// VALIDATION RULE - …` line. Their syntax follows the generated file's extension, not
`destination_language`: `--` in `.sql`, `@* … *@` in `.cshtml` and `.razor`, `<!-- … -->`
in `.md` and `.html`, `'` in `.puml`, `//` in `.cs`, `.ts` and `.js`. Another extension
takes that of `destination_language` (`--` for `MySQL`, `<!-- … -->` for `HTML`, `'` for
`PUML`, `//` otherwise).

### Filters

Filters narrow what a loop matches. Multiple filters are **AND**-ed; prefix with `!` to negate.

**Model filters:** `[AG]` aggregate root · `[EN]` entity · `[TR]` transient · `[VO]` value object · `[CT]` change-tracked · `[C]` has component · `[R]` has resources · `[CH]` element of a list navigation (`->x[]`), to write it through its parent

**Property filters:** `[S]` simple type · `[E]` enum · `[M]` model ref · `[R]` external ref · `[NO]` normal · `[CA]` calculated · `[NP]` non-persisted · `[N]` nullable · `[NN]` non-nullable · `[AR]` array · `[NAR]` not array · `[SNA]` single nav · `[LNA]` list nav · `[SY]` / `[NSY]` synchronized nav or not · `[K]` / `[NK]` part of the composite key or not · `[BL]` / `[NBL]` list navigation with a `back_link_navigation` (and no `join_navigation`) or not · `[JN]` / `[NJN]` list navigation with a `join_navigation` or not · `[PL]` / `[NPL]` the child's reference to the parent of a list navigation (the only reference to the parent, or the one `back_link_navigation` names) or not · `[DIS]` also the properties with `is_disabled` (the only filter that adds: without it, a loop leaves them out)

A table in one loop, in column order, whatever the kind of property:

```sql
    #region foreach PROPERTY[NO][NAR][DIS]
    [_SQLNAME_] _SQLTYPE_ _SQLNULL__SQLDEFAULT_,
#endregion foreach PROPERTY
```

```csharp
#region foreach MODEL[AG][EN]
public partial class _CLASSNAME_
{
    #region foreach PROPERTY[S][NO]
    public _SIMPLE__TYPE_ _SIMPLE__PROPERTYNAME_ { get; set; } = _DEFAULT_VALUE_;
    #endregion foreach PROPERTY
}
#endregion foreach MODEL
```

### Conditional removal markers

```
#region to remove if CONDITION
    ... stripped when condition is true ...
#endregion to remove if CONDITION
```

| Condition | Removed when… |
|---|---|
| `ANONYMOUS` | Endpoint is anonymous |
| `NOT_ANONYMOUS` | Endpoint requires authentication |
| `NOT_GETBYQUERY` / `NOT_GETBYID` / `NOT_ADD` / `NOT_UPDATE` / `NOT_REMOVE` | Corresponding endpoint is absent |
| `NO_LABEL` / `LABEL` | Model has no / has a label field |
| `NO_COLLECTION` / `COLLECTION` | Model has no / has a list navigation (`->child[]`, `~>child[]`) |
| `NO_RULE` / `RULE` | Model declares no / at least one rule (`rules:`) |
| `NO_REMOVE_RULE` / `REMOVE_RULE` | Model declares no / at least one `before_remove` or `after_remove` rule: a remove that runs rules loads the entity first |
| `NO_CHANGE_TRACKING` | Model has no change tracking |
| `PRIVATE_ID` | Entity has a private identity |
| `COMPOSED_ID` / `NOT_COMPOSED_ID` | Model has / has no composite `key` |
| `NO_ID_COLUMN_NAME` | Model does not declare `id_column_name` |
| `ZERO_IS_NO_REFERENCE` / `NOT_ZERO_IS_NO_REFERENCE` | `burgr.json` sets / does not set `"ZeroIsNoReference": true` |
| `NOT_LISTCOMPONENT` / `NOT_DETAILSCOMPONENT` | Component presence |
| `NO_LISTCOMPONENT_RIGHT` / `LISTCOMPONENT_RIGHT` | The `list` component declares no / a `mandatory_right` (both removed without the component) |
| `NO_DETAILSCOMPONENT_RIGHT` / `DETAILSCOMPONENT_RIGHT` | Same for the `details` component |
| `NO_DESCRIPTION` / `DESCRIPTION` | In a `PROPERTY` or `RULE` loop: the property or rule has no / has an end-of-line comment in the model |
| `SCAFFOLD` | Burgr runs with `--scaffold`. Anywhere in a template, typically the header of a generated file (`// <auto-generated>…`), which a scaffolded file, yours, must not carry; the region goes with its lines, and its marker lines go when generating |

Use `#region to remove at generation` for placeholder code that should always be stripped (e.g. IDE-only constants).

### Custom regions

```csharp
#region foreach RULE[BA]
    #region Custom _RULE_
    private Task<bool> _RULE_(CLASSNAME entity) => Task.FromResult(true);
    #endregion Custom _RULE_
#endregion foreach RULE
```

A place for code written by hand in a scaffolded C# file, without a partial class in a
second file (see [Scaffolding](#scaffolding-write-once-then-own-the-code)):

- the template writes the default body, which should compile: in a new file, and in an
  existing one when the region is new;
- the name follows `Custom`, case included (`#region custom` is an ordinary region, rewritten
  like the rest of the file), and is unique in the file: in a loop, a token makes it so;
- when scaffolding, the markers stay in the file, for the next `--rewrite`. When generating,
  the default body stays and its marker lines go: a generated file is not edited;
- a region with no end, ended by another one, inside another one, or named like another one
  is refused: in the generated content, the file is not written and burgr fails, naming it;
  in an existing file, the file is skipped and listed;
- only in `.cs` files: elsewhere the markers are ordinary text.

### Placeholder tokens

| Token | Replaced with |
|---|---|
| `_CLASSNAME_` | PascalCase class name |
| `_DOMAINTYPE_` | Domain folder (`Aggregates`, `Entities`, …) |
| `_IDENTITY_KEY_TYPE_` | Key type (`Guid`, `int`, …) |
| `_PROPERTYNAME_` | camelCase property name |
| `_PROPERTYTYPE_` | Property type name |
| `_SIMPLE__PROPERTYNAME_` / `_SIMPLE__TYPE_` | Simple-typed property name / type |
| `_SQLTYPE_` | SQL Server column type of a simple, enum or reference property, in any `PROPERTY` loop, without `NULL`: `INT`, `BIGINT`, `BIT`, `DECIMAL(18,2)`, `DATETIME2`, `TIME`, `UNIQUEIDENTIFIER`, `NVARCHAR(<field size>)` (`NVARCHAR(255)` without `field_size`, `NVARCHAR(MAX)` for `text`), `INT` for an enum, the type of the referenced key for a reference (`BIGINT` for `long`, `UNIQUEIDENTIFIER` for `Guid`). Replaced through the `SqlTypes` of `burgr-templates.json`. Refused on a list or a reference to a value object |
| `_SQLNAME_` | Column name of any property: the PascalCase property name, `FooId` for a reference |
| `_SQLNULL_` | `NULL` or `NOT NULL` |
| `_SQLDEFAULT_` | ` DEFAULT (<default_value>)`, with its leading space; empty without `default_value` |
| `_SQLREFTABLE_` | Table of the object a reference (`[M]`, `[R]`) points to, for a foreign key: the `Tables` entry of `ExternalModules` for an external object, else the PascalCase plural, as `_PROPERTYTYPES_` (`table_name` aside, as `_CLASSNAMES_`). Refused on a property that is not a reference |
| `_ENUM__PROPERTYNAME_` / `_ENUMNULLABLETYPE_` | Enum property name / nullable type |
| `_FIELDNAME_` | Backing field name (prefixed `_`) |
| `_DEFAULT_VALUE_` | Default value for the property type |
| `_ISNULL_` | `?` when nullable, empty otherwise |
| `_LABEL_` | Value of the `is_label` property |
| `_KEYINDEX_` | Position (from 0) of a `[K]` property in the composite key |
| `_KEYCOLUMNS_` | Key members of the model, in key order, joined by `, `: `CategoryId, Day` for `key: [category, day]` (`FooId` for a reference), `Id` (or the PascalCase `id_column_name`) without a key. For a primary key list, where a `PROPERTY[K]` loop would leave a trailing comma |
| `IDCOLUMNNAME` | `id_column_name` of the model |
| `_LISTRIGHT_` / `_DETAILSRIGHT_` | `mandatory_right` of the `list` / `details` component |
| `_DESCRIPTION_` | In a `PROPERTY` or `RULE` loop: the end-of-line comment of its line in the model, empty without one. As written, without escaping: in C#, put it in a `//` comment rather than an XML doc comment, where `<` or `&` would break it |
| `_CALCULATED__*_` / `_NONPERSISTED__*_` / `_NAVIGATION__*_` | Variants for calculated / non-persisted / navigation properties |
| `_FORLIST__*_` / `_REF__*_` | Variants for list and cross-module properties |
| `DEPENDENCYNAMESPACE` | Root namespace of the referenced module |
| `MODELNAME` | Snake_case model name |
| `MINSIZE` / `FIELDSIZE` | Min / max field size |

### Module tokens

Unlike the tokens above, which are replaced inside loop regions, the module tokens are
replaced in the whole file, model names included, and in the `file_suffix` and
`destination_suffix` of `burgr.yaml` (`destination_suffix: Tables|_MODULE_` writes to
`Tables/Library`). Their names are set by the `Tokens` of `burgr-templates.json`:

| Role | Default | Recommended | Replaced with |
|---|---|---|---|
| `ModuleNamespace` | `MetaCorp.Template` | `_MODULE_NAMESPACE_` | Namespace of the module (`Acme.Library`) |
| `Module` | `Template` | `_MODULE_` | Short name of the module (`Library`) |
| `ModuleSlug` | `SlugTemplate` | `_MODULE_SLUG_` | Slug of the module (`library`) |
| `Area` | none | `_AREA_` | Area of the module, from the `area:` of the model (`TimedProduction`) |
| `AreaSlug` | none | `_AREA_SLUG_` | Slug of the area (`timed-production`) |

The area tokens are replaced only when the set declares them. Without an area, a token goes
with the separator before it (`.`, `|`, `/` or `\`): `namespace _MODULE_NAMESPACE_.Business._AREA_.Services`
gives `Acme.Library.Business.Services`, `destination_suffix: Services|_AREA_` writes to
`Services`. An area named like a class of the module makes a namespace hide that class
(CS0118): name it otherwise.

The defaults are kept for compatibility with existing template sets, but `Template` is an
ordinary word: a model `email_template` gives a class `EmailTemplate` that comes out as
`EmailLibrary`. A new template set declares the recommended names, as Mini does.

### Project files

A C# project that does not exist yet is created with the first of:

1. the `project_file` of the template folder writing to it, declared next to
   `source_templates` in its `burgr.yaml` (a path relative to the folder);
2. the `ProjectFile` of the template set's `burgr-templates.json`;
3. a plain `net10.0` class library.

With `force_separate_dll: true`, the templates of a folder write to a project of their own,
`<module>.<destination_suffix>`: a layered set gives each layer its project file (class
library, Web SDK, test project…). In a project file, the module namespace token stands for
the assembly name (`Acme.Library.Domain`) and the module token for the module without the
layer, to reference another layer:

```xml
<ProjectReference Include="../_MODULE_.Domain/_MODULE_.Domain.csproj" />
```

burgr refuses two template folders declaring different project files for the same project.
An existing project file is never touched, and a folder that already holds a project file
under another name (`Acme.Shop.csproj`, `Shop.Database.sqlproj`) gets none. Only a `.cs`
file calls for a project: a `.md` or `.sql` file of a C# template leaves its folder without one.

### Per-model files

A template with `is_generate_per_model_description: true` writes one file per model,
named `<model><file_suffix>`: the model name in PascalCase for a C# template
(`ProductTagValidator.cs`), as written in the spec otherwise (`product_tag.html`).

`CLASSNAME` and `_CLASSNAMES_` in `file_suffix` place the model name, singular or plural,
in PascalCase, and nothing is prepended: the name can then sit in a folder or in the
middle of the file name.

```yaml
source_templates:
  details_view:
    source: Details.cshtml.tpl
    file_suffix: CLASSNAME/Partial/Details_CLASSNAME.cshtml   # ProductTag/Partial/Details_ProductTag.cshtml
    destination_suffix: Views
    destination_language: CS
    is_generate_per_model_description: true
  table:
    source: Table.sql.tpl
    file_suffix: _CLASSNAMES_.sql                             # ProductTags.sql
    destination_suffix: Tables
    destination_language: CS
    is_generate_per_model_description: true
```

### Per-module files

A template without `is_generate_per_model_description` writes one file per module, named
`<module><file_suffix>`, its `#region foreach MODEL` loops covering every model.
`file_name` in place of `file_suffix` gives the whole name, without the module name: with
`OverrideDestination`, the folder that receives it says what it describes.

```yaml
source_templates:
  api:
    source: Api.md.tpl
    file_name: api.md          # docs/Features/Shop/api.md, with "OverrideDestination": "Docs=docs/Features/Shop"
    destination_suffix: ""
    destination_language: CS
```

burgr refuses `file_name` with `file_suffix`, `is_generate_per_model_description` or
`file_kind: framework`.

### Framework files

The behavior that is the same for every model (base classes, unit of work, error
mapping…) belongs to the template set, not to the generated code. A template marked
`file_kind: framework` in `burgr.yaml` (default `generated`) holds such a file:

```yaml
source_templates:
  aggregate_root:
    source: AggregateRoot.cs.tpl
    file_suffix: AggregateRoot.cs
    destination_suffix: Domain
    destination_language: CS
    file_kind: framework
```

- It is written once per module, named after `file_suffix` alone with
  `FrameworkFileSuffix` (`AggregateRoot.f.cs`), and rewritten at each generation: a new
  version of the template set fixes it. A framework file the set no longer produces is
  deleted from its folder.
- It must not depend on the model: burgr refuses a framework template containing a
  `#region foreach`. Only the [module tokens](#module-tokens) are replaced.
- It is kept as written, blank lines and block comments included (other templates lose
  every `/*` and `*/`, which lets them write `_ENUMTYPE_/*_ISNULL_*/` and stay valid code):
  it is meant to be read. The hook of a template set's harness lets AI agents read it, and
  refuses to edit it.

---

## Directory layout

```
specs/
  .models/
    Module1/
      aggregate_roots.yaml
      entities.yaml
      value_objects.yaml
      transients.yaml
      services.yaml
    Module2/
      aggregate_roots.yaml
  burgr.json
```

`burgr.json` must sit at the root of the directory passed to `dotnet burgr`. Sub-directories are scanned recursively.

---

## Samples

| Sample | Description |
|---|---|
| [`Samples/2. User management API`](src/Samples/2.%20User%20management%20API) | The Onion template set: Domain, Application, Infrastructure, Api and Tests projects, a class diagram, entities, a value object stored as JSON, services, factories and rules with hand-written implementations, in-process events, synchronized children, rights, JWT authentication, paging and sorting, integration tests |
| [`Samples/3. Mini API`](src/Samples/3.%20Mini%20API) | The default Mini template set: Minimal API + EF Core, a hand-written calculated property and validation rule, integration tests |

---

## License

[MIT](LICENSE)