using BackendAba.Models;
using BackendAba.Services;
using BackendAba.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static BackendAba.Tests.Infrastructure.Requests;

namespace BackendAba.Tests.Services;

[Collection(PostgresCollection.Name)]
public sealed class PosStoreCatalogTests(PostgresFixture postgres) : IDisposable
{
    private readonly TestDatabase database = new(postgres);

    public void Dispose() => database.Dispose();

    private PosStore NewStore() => new(database.CreateContext());

    [Fact]
    public void Inventario_separa_bultos_sellados_kilos_abiertos_y_piezas()
    {
        var bagId = NewStore().RegisterPurchase(Purchase(BagLine(bags: 3, purchaseCost: 900m)))[0].ProductId;
        NewStore().RegisterPurchase(Purchase(UnitLine(quantity: 4m)));
        NewStore().RegisterSaleBatch(Sale(Line(bagId, SaleUnit.Kg, 15)));

        var inventory = NewStore().GetInventory();

        var bags = Assert.Single(inventory, item => item.Product.Name == "Maiz quebrado");
        Assert.Equal(2, bags.SealedBags);
        Assert.Equal(25m, bags.OpenKg);
        Assert.Equal(0m, bags.QuantityTotal);
        var pieces = Assert.Single(inventory, item => item.Product.Name == "Correa");
        Assert.Equal(0, pieces.SealedBags);
        Assert.Equal(4m, pieces.QuantityTotal);
    }

    [Fact]
    public void Los_datos_de_compra_salen_del_lote_mas_reciente_de_cada_producto()
    {
        NewStore().RegisterPurchase(Purchase(BagLine(markedKg: 40m, salePriceBag: 400m, salePriceKg: 11m)));
        Thread.Sleep(5);
        NewStore().RegisterPurchase(Purchase(BagLine(markedKg: 25m, salePriceBag: 350m, salePriceKg: 15m)));
        NewStore().RegisterPurchase(Purchase(UnitLine(salePricePiece: 80m)));
        Thread.Sleep(5);
        NewStore().RegisterPurchase(Purchase(UnitLine(salePricePiece: 95m)));
        NewStore().AddProduct(new CreateProductRequest("Sin compras", "General", 0));

        var defaults = NewStore().GetPurchaseDefaults();

        Assert.Equal(["Correa", "Maiz quebrado"], defaults.Select(item => item.Name));
        var bag = defaults[1];
        Assert.Equal(ProductKind.Bag, bag.Kind);
        Assert.Equal("Grano", bag.Category);
        Assert.Equal(25m, bag.MarkedKg);
        Assert.Equal(350m, bag.SalePriceBag);
        Assert.Equal(15m, bag.SalePriceKg);
        var unit = defaults[0];
        Assert.Equal(ProductKind.Unit, unit.Kind);
        Assert.Equal("Accesorio", unit.Category);
        Assert.Null(unit.MarkedKg);
        Assert.Equal(95m, unit.SalePriceBag);
        Assert.Null(unit.SalePriceKg);
    }

    [Fact]
    public void Marca_por_surtir_cuando_los_bultos_sellados_no_pasan_del_minimo()
    {
        var product = NewStore().AddProduct(new CreateProductRequest("Alimento engorda", "Balanceado", 2));
        NewStore().RegisterPurchase(Purchase(BagLine(productName: "Alimento engorda", bags: 2)));
        Assert.True(Assert.Single(NewStore().GetInventory()).NeedsRestock);

        NewStore().RegisterPurchase(Purchase(BagLine(productName: "Alimento engorda", bags: 1)));
        var item = Assert.Single(NewStore().GetInventory());
        Assert.Equal(product.Id, item.Product.Id);
        Assert.False(item.NeedsRestock);
    }

    [Fact]
    public void Da_de_alta_productos_sin_espacios_y_los_lista_por_nombre()
    {
        NewStore().AddProduct(new CreateProductRequest("  Salvado ", " Forraje ", 3));
        NewStore().AddProduct(new CreateProductRequest("Alimento", "Balanceado", 1));

        var products = NewStore().GetProducts();

        Assert.Equal(["Alimento", "Salvado"], products.Select(product => product.Name));
        Assert.Equal("Forraje", products[1].Category);
        Assert.Equal(3, products[1].MinBags);
    }

    [Fact]
    public void Lista_los_lotes_con_su_proveedor()
    {
        NewStore().RegisterPurchase(Purchase(BagLine(bags: 2)));

        var lots = NewStore().GetLots();

        Assert.Equal(2, lots.Count);
        Assert.All(lots, lot =>
        {
            Assert.Equal("Granos del Norte", lot.Supplier);
            Assert.Equal("5551234567", lot.SupplierPhone);
            Assert.Equal(BagStatus.Sealed, lot.Status);
        });
    }

    [Fact]
    public void Registra_gastos_sin_espacios_y_los_lista_del_mas_reciente()
    {
        var first = NewStore().RegisterExpense(new RegisterExpenseRequest(" Luz ", " Luz ", ExpenseArea.General, 300m, "  "));
        Thread.Sleep(5);
        NewStore().RegisterExpense(new RegisterExpenseRequest("Gasolina", "Insumos", ExpenseArea.Camioneta, 500m, " semana "));

        Assert.Equal("Luz", first.Concept);
        Assert.Null(first.Notes);
        var expenses = NewStore().GetExpenses();
        Assert.Equal(["Gasolina", "Luz"], expenses.Select(expense => expense.Concept));
        Assert.Equal(ExpenseArea.Camioneta, expenses[0].Area);
        Assert.Equal("semana", expenses[0].Notes);
    }

    [Fact]
    public void Resume_bultos_kilos_inversion_ingreso_ganancia_y_productos_por_surtir()
    {
        NewStore().AddProduct(new CreateProductRequest("Maiz quebrado", "Grano", 2));
        var bagId = NewStore().RegisterPurchase(Purchase(BagLine(bags: 2, purchaseCost: 600m)))[0].ProductId;
        NewStore().RegisterSaleBatch(Sale(Line(bagId, SaleUnit.Kg, 10)));

        var summary = NewStore().GetSummary();

        Assert.Equal(1, summary.BagsAvailable);
        Assert.Equal(30m, summary.OpenKgAvailable);
        Assert.Equal(600m, summary.Investment);
        Assert.Equal(110m, summary.Income);
        Assert.Equal(35m, summary.Profit);
        Assert.Equal(1, summary.LowStock);
    }

    [Theory]
    [InlineData("0409", "Aurelio")]
    [InlineData(" 2002 ", "Ana")]
    public void Autoriza_a_los_vendedores_conocidos(string sellerId, string name)
    {
        var authorization = NewStore().AuthorizeSeller(sellerId);

        Assert.True(authorization.Authorized);
        Assert.Equal(name, authorization.Seller?.Name);
    }

    [Theory]
    [InlineData("9999")]
    [InlineData("")]
    public void No_autoriza_a_vendedores_desconocidos(string sellerId)
    {
        var authorization = NewStore().AuthorizeSeller(sellerId);

        Assert.False(authorization.Authorized);
        Assert.Null(authorization.Seller);
    }

    [Fact]
    public void Rechaza_dar_de_alta_un_producto_que_ya_existe_escrito_distinto()
    {
        NewStore().AddProduct(new CreateProductRequest("Maiz quebrado", "Grano", 0));

        var error = Assert.Throws<InvalidOperationException>(() =>
            NewStore().AddProduct(new CreateProductRequest("Maíz  Quebrado", "Grano", 0)));

        Assert.Equal("Ya existe el producto Maiz quebrado.", error.Message);
        Assert.Single(NewStore().GetProducts());
    }

    [Fact]
    public void Todo_lo_que_se_agrega_guarda_cuando_se_creo_en_UTC()
    {
        var before = DateTime.UtcNow.AddSeconds(-1);
        var bagId = NewStore().RegisterPurchase(Purchase(BagLine(bags: 1), UnitLine()))[0].ProductId;
        NewStore().RegisterSaleBatch(Sale(Line(bagId, SaleUnit.Kg, 1)));
        NewStore().RegisterExpense(new RegisterExpenseRequest("Luz", "Luz", ExpenseArea.General, 300m, null));
        var after = DateTime.UtcNow.AddSeconds(1);

        using var db = database.CreateContext();
        var stamps = db.Products.Select(item => item.CreatedAt)
            .Concat(db.Suppliers.Select(item => item.CreatedAt))
            .Concat(db.BagLots.Select(item => item.CreatedAt))
            .Concat(db.UnitLots.Select(item => item.CreatedAt))
            .Concat(db.Purchases.Select(item => item.CreatedAt))
            .Concat(db.Sales.Select(item => item.CreatedAt))
            .Concat(db.SaleLines.Select(item => item.CreatedAt))
            .Concat(db.Expenses.Select(item => item.CreatedAt))
            .ToList();
        Assert.Equal(10, stamps.Count);
        Assert.All(stamps, stamp =>
        {
            Assert.Equal(DateTimeKind.Utc, stamp.Kind);
            Assert.InRange(stamp, before, after);
        });
    }

    [Fact]
    public void La_base_rechaza_un_bulto_con_mas_kilos_restantes_que_marcados()
    {
        var productId = NewStore().RegisterPurchase(Purchase(BagLine(bags: 1)))[0].ProductId;

        using (var db = database.CreateContext())
        {
            var lot = db.BagLots.Single();
            lot.RemainingKg = lot.MarkedKg + 1;
            Assert.Throws<DbUpdateException>(() => db.SaveChanges());
        }

        using var check = database.CreateContext();
        Assert.Equal(40m, check.BagLots.Single(lot => lot.ProductId == productId).RemainingKg);
    }

    [Fact]
    public void La_siembra_carga_tres_productos_con_bultos_y_no_se_repite()
    {
        using (var db = database.CreateContext())
        {
            PosStore.Seed(db);
            PosStore.Seed(db);
        }

        var inventory = NewStore().GetInventory();
        Assert.Equal(3, inventory.Count);
        Assert.Equal(5, inventory.Sum(item => item.SealedBags));
    }

    [Fact]
    public void La_siembra_no_toca_una_base_que_ya_tiene_productos()
    {
        NewStore().AddProduct(new CreateProductRequest("Propio", "General", 0));

        using (var db = database.CreateContext())
        {
            PosStore.Seed(db);
        }

        Assert.Equal("Propio", Assert.Single(NewStore().GetProducts()).Name);
    }
}
