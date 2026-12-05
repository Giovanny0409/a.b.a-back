# Guía y Principios de Desarrollo — ABA Backend

> **Este archivo es la fuente única de verdad para el flujo de trabajo de este repositorio.**
> Claude debe leerlo y aplicarlo antes de cualquier cambio.
> Es la contraparte de `CLAUDE.md` en el repositorio del frontend (`a.b.a-front`) — mismo equipo,
> mismas convenciones de Git; este archivo se enfoca en lo específico del backend.
>
> **Antes de empezar, `../a.b.a-front/docs/PENDIENTES.md`.** Los pendientes, decisiones y deuda de los dos
> repos viven ahí, igual que la planeación de OpenSpec. Lo que aparezca y no sea del cambio en curso se
> registra ahí (columna Repo = back) y no se corrige en ese cambio.

---

## Contexto del proyecto

- API para el punto de venta de **Alimentos Balanceados Alonso** (forrajería): productos, proveedores, compras
  (bultos y productos varios), ventas (bulto, kilo, pieza), inventario y gastos.
- Este repositorio (`backend-aba`, remoto `a.b.a-back`) es el **backend**. El frontend Angular vive por separado en
  el repo hermano `../a.b.a-front` (remoto `a.b.a-front`) y corre en
  `http://localhost:4200`, consumiendo esta API en `http://localhost:5028/api`. Son **repos de Git independientes**.
- Un cambio de contrato aquí (forma del JSON, nuevo endpoint, campo removido) casi siempre requiere el commit
  correspondiente en `a.b.a-front` — valida siempre contra `core/pos.models.ts` y `core/pos-api.service.ts` del
  frontend, no solo contra lo que parezca razonable desde el backend.
- La planeación de cambios con OpenSpec (`proposal.md`, `design.md`, `tasks.md`, `spec.md`) vive en el repo del
  frontend, bajo `openspec/changes/<id>/`, aunque el cambio toque este backend — no se duplica un `openspec/` aparte
  aquí.

## Stack del proyecto

- **ASP.NET Core 9** (Web API, controladores).
- **Entity Framework Core 9 + PostgreSQL 17** (Npgsql, nombres en `snake_case`). En desarrollo la base corre en
  Docker con `compose.dev.yml` (`docker compose -f compose.dev.yml up -d --wait`); **Docker Desktop es requisito**
  para `dotnet run` y `dotnet test`. La cadena de conexión de desarrollo está en `appsettings.Development.json`;
  `appsettings.json` no lleva ninguna (en producción llega por `ConnectionStrings__DefaultConnection`).
- **Migraciones de EF Core** para el esquema (`dotnet ef migrations add <Nombre>`, aplicadas con `Database.Migrate()`
  en `Program.cs`). No usar `EnsureCreated()` — no soporta cambios de esquema sobre una base ya existente.
- **Serilog** para logging (consola + archivo en `logs/`, no versionado).
- **Swashbuckle/Swagger** para explorar la API en `http://localhost:5028/swagger`.
- **xUnit** en `tests/BackendAba.Tests` (en `backend-aba.sln`; `backend-aba.csproj` excluye `tests/**`):
  `PosStore` con las migraciones reales, y la API por HTTP con `WebApplicationFactory<Program>`, contra un
  PostgreSQL desechable de **Testcontainers** (`PostgresFixture`: un contenedor por corrida, una base por prueba
  copiada de una plantilla migrada). Nunca usan la base de desarrollo. Se corren con `dotnet test` desde la raíz.

## Flujo de trabajo Git

### Ramas base

- **`main`**: rama estable. No se trabaja directo sobre ella.
- **`dev`**: rama de integración. Toda rama de cambio se crea **a partir de `dev`**, nunca de `main`.
- Mismo modelo que en `a.b.a-front`.

### Nomenclatura de ramas

- Formato: `dev-<tipo>-<descripcion-en-kebab-case>`, creada desde `dev`.
- `<tipo>`: `feat`, `fix`, `chore`, `refactor`, `docs`, `test`, `perf`, `style`.
- Ejemplos: `dev-feat-alerta-stock-bajo`, `dev-fix-costo-por-pieza`.

**Comportamiento de Claude:** crea la rama él mismo desde `origin/dev`, con el mismo nombre que la rama del
front cuando el cambio toca los dos repos.

### Mensajes de commit

- Formato: `tipo(scope): descripción en minúscula`, **en inglés**.
- `scope`: área afectada (ej. `purchases`, `sales`, `inventory`, `expenses`, `suppliers`).
- Ejemplo: `feat(expenses): add expenses controller backed by ExpenseEntity`

**Comportamiento de Claude:** hace los commits él mismo cuando una unidad de trabajo queda completa y
`dotnet test` pasa. Cada commit hace una sola cosa, y lo que cambia lleva sus pruebas en el mismo commit. Una
prueba que falla por algo anterior al cambio se registra en `../a.b.a-front/docs/PENDIENTES.md` y se marca con
`Skip` citando su ID, nunca se debilita.

### Pull Request

- Mismo formato que en `a.b.a-front`: título igual al commit, descripción en español con `## Resumen`,
  `## Cambios`, `## Pruebas`, `## Nota / deuda` (opcional).
- **Pregunta antes** de hacer push y de abrir el PR con `gh pr create` hacia `dev`, igual que en el front. Nunca
  fusiona un PR.
- La memoria del agente es solo para hechos de la máquina; lo del proyecto va al repositorio.

## Principios de desarrollo

- **Sin código huérfano**: si un campo/endpoint deja de usarse desde el frontend, se elimina aquí también (no dejarlo
  "por si acaso"). Ejemplo ya resuelto: `RealKg`/`RealKgTotal` se quitaron por completo del modelo.
- **Un lote = un costo**: el patrón de costeo por lote (`BagLotEntity` para bultos, `UnitLotEntity` para productos
  varios) es el único mecanismo de costo/ganancia del sistema — no introducir un camino alterno de costo promedio
  sin lote.
- **Nombres duplicados se resuelven, no se acumulan**: productos y proveedores se buscan por `NormalizedName`
  (`NameNormalizer.Normalize`: sin espacios de más, sin acentos, en minúsculas) antes de crear uno nuevo, primero en
  lo agregado en la misma operación y después en la base, tanto en altas explícitas como en altas implícitas desde
  una compra. El índice único de la base es la última defensa.
- **Fechas en UTC**: se escribe `DateTime.UtcNow`; la base guarda `timestamptz` y la API responde con `Z`.
- **No dejar migraciones a medias**: todo cambio de modelo va acompañado de su migración de EF Core en el mismo
  cambio; no se difiere para "después".

## Base de datos local

- La base de desarrollo es el PostgreSQL de `compose.dev.yml`, con sus datos en el volumen `aba_pg_dev`. `dotnet run`
  aplica las migraciones y siembra 3 productos de demo vía `PosStore.Seed` si está vacía. Hasta la entrega todo lo
  que hay ahí es de prueba (D-06).
- Si cambias el modelo: genera la migración (`dotnet ef migrations add <Nombre>`; la herramienta se instala con
  `dotnet tool install --global dotnet-ef --version 9.0.9`) y revisa su SQL con `dotnet ef migrations script`.
- Empezar de cero borra todos los datos de desarrollo (`docker compose -f compose.dev.yml down -v`): se pregunta
  antes, igual que cualquier acción difícil de revertir.
