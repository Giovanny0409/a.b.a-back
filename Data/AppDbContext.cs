using BackendAba.Models;
using Microsoft.EntityFrameworkCore;

namespace BackendAba.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<ProductEntity> Products => Set<ProductEntity>();
    public DbSet<SupplierEntity> Suppliers => Set<SupplierEntity>();
    public DbSet<BagLotEntity> BagLots => Set<BagLotEntity>();
    public DbSet<UnitLotEntity> UnitLots => Set<UnitLotEntity>();
    public DbSet<PurchaseEntity> Purchases => Set<PurchaseEntity>();
    public DbSet<SaleEntity> Sales => Set<SaleEntity>();
    public DbSet<SaleLineEntity> SaleLines => Set<SaleLineEntity>();
    public DbSet<ExpenseEntity> Expenses => Set<ExpenseEntity>();

    /// <summary>
    /// Proveedor y convenciones de la base, en un solo lugar para la API (Program.cs), las herramientas de
    /// EF y las pruebas: PostgreSQL con nombres de tablas y columnas en snake_case, y
    /// <c>CreatedAt</c> lleno al agregar.
    /// </summary>
    public static void Configure(DbContextOptionsBuilder options, string connectionString)
    {
        options.UseNpgsql(connectionString).UseSnakeCaseNamingConvention();
        options.AddInterceptors(CreatedAtInterceptor.Instance);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Dinero por omisión; costos unitarios y cantidades se sobrescriben por propiedad.
        configurationBuilder.Properties<decimal>().HavePrecision(12, 2);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ProductEntity>(entity =>
        {
            entity.ToTable(table => table.HasCheckConstraint("ck_products_min_bags", "min_bags >= 0"));
            entity.HasKey(product => product.Id);
            entity.Property(product => product.Name).HasMaxLength(160).IsRequired();
            entity.Property(product => product.NormalizedName).HasMaxLength(160).IsRequired();
            entity.HasIndex(product => product.NormalizedName).IsUnique();
            entity.Property(product => product.Category).HasMaxLength(120).IsRequired();
            entity.Property(product => product.Kind).HasConversion<string>().HasMaxLength(20);
        });

        modelBuilder.Entity<SupplierEntity>(entity =>
        {
            entity.HasKey(supplier => supplier.Id);
            entity.Property(supplier => supplier.Name).HasMaxLength(160).IsRequired();
            entity.Property(supplier => supplier.NormalizedName).HasMaxLength(160).IsRequired();
            entity.HasIndex(supplier => supplier.NormalizedName).IsUnique();
            entity.Property(supplier => supplier.Phone).HasMaxLength(40);
        });

        modelBuilder.Entity<BagLotEntity>(entity =>
        {
            entity.ToTable(table =>
            {
                table.HasCheckConstraint("ck_bag_lots_marked_kg", "marked_kg >= 0");
                table.HasCheckConstraint("ck_bag_lots_remaining_kg", "remaining_kg >= 0 AND remaining_kg <= marked_kg");
                table.HasCheckConstraint("ck_bag_lots_purchase_cost", "purchase_cost >= 0");
                table.HasCheckConstraint("ck_bag_lots_sale_price_bag", "sale_price_bag >= 0");
                table.HasCheckConstraint("ck_bag_lots_sale_price_kg", "sale_price_kg >= 0");
            });
            entity.HasKey(lot => lot.Id);
            entity.Property(lot => lot.Status).HasConversion<string>().HasMaxLength(20);
            entity.Property(lot => lot.MarkedKg).HasPrecision(12, 3);
            entity.Property(lot => lot.RemainingKg).HasPrecision(12, 3);
            entity.Property(lot => lot.PurchaseCost).HasPrecision(14, 4);
            entity.Property(lot => lot.Version).IsRowVersion();
            entity.HasIndex(lot => new { lot.ProductId, lot.Status, lot.PurchasedAt });
            entity.HasOne(lot => lot.Product)
                .WithMany(product => product.Lots)
                .HasForeignKey(lot => lot.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(lot => lot.Supplier)
                .WithMany()
                .HasForeignKey(lot => lot.SupplierId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<UnitLotEntity>(entity =>
        {
            entity.ToTable(table =>
            {
                table.HasCheckConstraint("ck_unit_lots_quantity", "quantity > 0");
                table.HasCheckConstraint("ck_unit_lots_remaining_quantity", "remaining_quantity >= 0 AND remaining_quantity <= quantity");
                table.HasCheckConstraint("ck_unit_lots_purchase_cost", "purchase_cost >= 0");
                table.HasCheckConstraint("ck_unit_lots_sale_price_piece", "sale_price_piece >= 0");
            });
            entity.HasKey(lot => lot.Id);
            entity.Property(lot => lot.Quantity).HasPrecision(12, 3);
            entity.Property(lot => lot.RemainingQuantity).HasPrecision(12, 3);
            entity.Property(lot => lot.Version).IsRowVersion();
            entity.HasIndex(lot => new { lot.ProductId, lot.PurchasedAt });
            entity.HasOne(lot => lot.Product)
                .WithMany(product => product.UnitLots)
                .HasForeignKey(lot => lot.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(lot => lot.Supplier)
                .WithMany()
                .HasForeignKey(lot => lot.SupplierId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PurchaseEntity>(entity =>
        {
            entity.ToTable(table => table.HasCheckConstraint("ck_purchases_investment", "investment >= 0"));
            entity.HasKey(purchase => purchase.Id);
            entity.Property(purchase => purchase.Kind).HasConversion<string>().HasMaxLength(20);
            entity.Property(purchase => purchase.ProductName).HasMaxLength(160).IsRequired();
            entity.Property(purchase => purchase.Category).HasMaxLength(120);
            entity.Property(purchase => purchase.Quantity).HasPrecision(12, 3);
            entity.Property(purchase => purchase.MarkedKg).HasPrecision(12, 3);
            entity.HasIndex(purchase => purchase.PurchasedAt);
            entity.HasOne(purchase => purchase.Product)
                .WithMany()
                .HasForeignKey(purchase => purchase.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(purchase => purchase.Supplier)
                .WithMany()
                .HasForeignKey(purchase => purchase.SupplierId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SaleEntity>(entity =>
        {
            entity.HasKey(sale => sale.Id);
            entity.Property(sale => sale.Customer).HasMaxLength(160).IsRequired();
            entity.HasIndex(sale => sale.SoldAt);
        });

        modelBuilder.Entity<SaleLineEntity>(entity =>
        {
            entity.ToTable(table =>
            {
                table.HasCheckConstraint("ck_sale_lines_quantity", "quantity > 0");
                table.HasCheckConstraint("ck_sale_lines_unit_price", "unit_price >= 0");
            });
            entity.HasKey(line => line.Id);
            entity.Property(line => line.ProductName).HasMaxLength(160).IsRequired();
            entity.Property(line => line.Unit).HasConversion<string>().HasMaxLength(20);
            entity.Property(line => line.Quantity).HasPrecision(12, 3);
            entity.HasOne(line => line.Sale)
                .WithMany(sale => sale.Lines)
                .HasForeignKey(line => line.SaleId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(line => line.Product)
                .WithMany()
                .HasForeignKey(line => line.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ExpenseEntity>(entity =>
        {
            entity.ToTable(table => table.HasCheckConstraint("ck_expenses_amount", "amount > 0"));
            entity.HasKey(expense => expense.Id);
            entity.Property(expense => expense.Concept).HasMaxLength(160).IsRequired();
            entity.Property(expense => expense.Category).HasMaxLength(120).IsRequired();
            entity.Property(expense => expense.Area).HasConversion<string>().HasMaxLength(20);
            entity.Property(expense => expense.Notes).HasMaxLength(400);
            entity.HasIndex(expense => expense.ExpenseAt);
        });
    }
}

/// <summary>Entidades que guardan cuándo se agregaron. Lo llena <see cref="CreatedAtInterceptor"/>.</summary>
public interface IHasCreatedAt
{
    DateTime CreatedAt { get; set; }
}

public sealed class ProductEntity : IHasCreatedAt
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    /// <summary>El nombre según <c>NameNormalizer.Normalize</c>; único entre los productos.</summary>
    public string NormalizedName { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public int MinBags { get; set; }
    public ProductKind Kind { get; set; }
    public List<BagLotEntity> Lots { get; set; } = new();
    public List<UnitLotEntity> UnitLots { get; set; } = new();
    public DateTime CreatedAt { get; set; }
}

public sealed class SupplierEntity : IHasCreatedAt
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    /// <summary>El nombre según <c>NameNormalizer.Normalize</c>; único entre los proveedores.</summary>
    public string NormalizedName { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class BagLotEntity : IHasCreatedAt
{
    public Guid Id { get; set; }
    public Guid ProductId { get; set; }
    public ProductEntity? Product { get; set; }
    public Guid SupplierId { get; set; }
    public SupplierEntity? Supplier { get; set; }
    public DateTime PurchasedAt { get; set; }
    public decimal MarkedKg { get; set; }
    public decimal PurchaseCost { get; set; }
    public decimal SalePriceBag { get; set; }
    public decimal SalePriceKg { get; set; }
    public BagStatus Status { get; set; }
    public decimal RemainingKg { get; set; }
    /// <summary>Token de concurrencia (<c>xmin</c>): una venta que choca con otra simultánea no se guarda.</summary>
    public uint Version { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class UnitLotEntity : IHasCreatedAt
{
    public Guid Id { get; set; }
    public Guid ProductId { get; set; }
    public ProductEntity? Product { get; set; }
    public Guid SupplierId { get; set; }
    public SupplierEntity? Supplier { get; set; }
    public DateTime PurchasedAt { get; set; }
    public decimal Quantity { get; set; }
    public decimal PurchaseCost { get; set; }
    public decimal SalePricePiece { get; set; }
    public decimal RemainingQuantity { get; set; }
    /// <summary>Token de concurrencia (<c>xmin</c>): una venta que choca con otra simultánea no se guarda.</summary>
    public uint Version { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class PurchaseEntity : IHasCreatedAt
{
    public Guid Id { get; set; }
    public DateTime PurchasedAt { get; set; }
    public PurchaseKind Kind { get; set; }
    public Guid ProductId { get; set; }
    public ProductEntity? Product { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public Guid SupplierId { get; set; }
    public SupplierEntity? Supplier { get; set; }
    public int? Bags { get; set; }
    public decimal? Quantity { get; set; }
    public decimal? MarkedKg { get; set; }
    public decimal Investment { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class SaleEntity : IHasCreatedAt
{
    public Guid Id { get; set; }
    public DateTime SoldAt { get; set; }
    public string Customer { get; set; } = string.Empty;
    public decimal Total { get; set; }
    public decimal Cost { get; set; }
    public decimal Profit { get; set; }
    public List<SaleLineEntity> Lines { get; set; } = new();
    public DateTime CreatedAt { get; set; }
}

public sealed class SaleLineEntity : IHasCreatedAt
{
    public Guid Id { get; set; }
    public Guid SaleId { get; set; }
    public SaleEntity? Sale { get; set; }
    public Guid ProductId { get; set; }
    public ProductEntity? Product { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public SaleUnit Unit { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Cost { get; set; }
    public decimal Total { get; set; }
    public decimal Profit { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class ExpenseEntity : IHasCreatedAt
{
    public Guid Id { get; set; }
    public DateTime ExpenseAt { get; set; }
    public string Concept { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public ExpenseArea Area { get; set; }
    public decimal Amount { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
}
