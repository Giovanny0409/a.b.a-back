# Backend A.B.A

API para el punto de venta de Alimentos Balanceados Alonso: productos, proveedores, compras (bultos y productos
varios), ventas (bulto, kilo, pieza), inventario y gastos. Contraparte del frontend Angular en `a.b.a-front`.

Los datos se guardan en PostgreSQL con Entity Framework Core (Npgsql). Al iniciar el backend se aplican las
migraciones de EF Core y se siembran 3 productos de demo si la base esta vacia.

## Requisitos

- .NET SDK 9.
- **Docker Desktop** abierto: la base de desarrollo y las pruebas corren en contenedores de PostgreSQL.

## Ejecutar

```powershell
docker compose -f compose.dev.yml up -d --wait   # PostgreSQL 17 en 127.0.0.1:5432
dotnet restore
dotnet run
```

Desde el front, `npm start` y `npm run test:e2e` levantan la base y el backend solos.

Swagger:

```text
http://localhost:5028/swagger
```

## Pruebas

```powershell
dotnet test
```

Corre `tests/BackendAba.Tests` (xUnit, en `backend-aba.sln`) contra un PostgreSQL desechable que levanta
Testcontainers (solo necesita Docker abierto; nunca toca la base de desarrollo). `Infrastructure/PostgresFixture`
arranca un contenedor por corrida y migra una base plantilla; cada prueba recibe su propia copia y la borra al
terminar.

- `Services/`: `PosStore` con las migraciones reales: compras de bultos y piezas, reutilización de producto y
  proveedor por nombre normalizado (también dentro de una misma compra), el tipo del producto (`bag`/`unit`) y las
  compras o ventas que no le corresponden, inventario, cotización y venta por bulto, kilo y pieza, ventas
  rechazadas, ventas y compras simultáneas, restricciones de la base, fechas de creación, datos de la última
  compra, gastos, resumen, vendedores y siembra.
- `Api/`: la API completa con `WebApplicationFactory<Program>` sobre su propia base: rutas, códigos de respuesta
  (incluido el `409` de dos cajas que cobran el mismo bulto), fechas en UTC con `Z` y propiedades en camelCase que
  consume el front.

## Endpoints

- `GET /api/dashboard/summary`
- `GET /api/products` (cada producto con su `kind`: `bag` o `unit`)
- `GET /api/products/purchase-defaults` (por producto con compras: tipo, categoría, kg por bulto y precios de venta
  de su lote más reciente; para `unit`, `salePriceBag` es el precio de la pieza)
- `POST /api/products` (el producto queda `bag`; `400 { message }` si ya existe uno con el mismo nombre normalizado)
- `GET /api/inventory`
- `GET /api/inventory/lots`
- `GET /api/purchases`
- `POST /api/purchases` (una o mas lineas `bag`/`unit`; da de alta producto y/o proveedor si no existen. La primera
  compra fija el tipo del producto; una línea con otro tipo responde `400 { message }`)
- `GET /api/sales`
- `GET /api/sales/quote` (`404` sin inventario; `400 { message }` si el modo no corresponde al tipo del producto,
  igual que `POST /api/sales/batch`)
- `POST /api/sales`
- `POST /api/sales/batch` (`409 { message }` si otra venta cambió el mismo lote mientras se cobraba; no se registra
  nada)
- `GET /api/expenses`
- `POST /api/expenses`
- `POST /api/sellers/authorize`
- `GET /api/history/sales`
- `GET /api/history/purchases`

## Base de datos

PostgreSQL 17. La cadena de conexion sale de `ConnectionStrings:DefaultConnection`: en desarrollo, de
`appsettings.Development.json` (la base de `compose.dev.yml`: `aba`/`aba`/`aba_dev`, solo en `127.0.0.1`); en
produccion, de la variable de entorno `ConnectionStrings__DefaultConnection`. Si falta, la API no arranca y lo dice
en el log.

- Tablas y columnas en `snake_case` (`EFCore.NamingConventions`), fechas `timestamptz` en UTC (la API responde con
  `Z`), dinero `numeric(12,2)`, costo por bulto `numeric(14,4)`, kilos y cantidades `numeric(12,3)`, enums como
  texto, IDs UUID v7 y `created_at` en todas las tablas.
- Productos y proveedores tienen `normalized_name` unico (sin espacios de mas, sin acentos, en minusculas;
  `Services/NameNormalizer.cs`).
- Los lotes usan `xmin` como token de concurrencia, y la base tiene restricciones `CHECK` para existencias, precios
  y montos.

El esquema se gestiona con migraciones de EF Core (`Migrations/`, desde `InitialPostgres`), no con
`EnsureCreated()` — un cambio de modelo siempre debe venir acompañado de su propia migracion
(`dotnet ef migrations add <Nombre>`). Los datos de desarrollo viven en el volumen de Docker `aba_pg_dev`; para
empezar de cero: `docker compose -f compose.dev.yml down -v`.
