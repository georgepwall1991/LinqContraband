using VerifyCS = Microsoft.CodeAnalysis.CSharp.Testing.XUnit.AnalyzerVerifier<
    LinqContraband.Analyzers.LC049_DecimalMissingPrecision.DecimalMissingPrecisionAnalyzer>;

namespace LinqContraband.Tests.Analyzers.LC049_DecimalMissingPrecision;

public class DecimalMissingPrecisionTests
{
    private const string Usings = @"
using System;
using System.Linq;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TestNamespace;
";

    private const string Mocks = @"
namespace System.ComponentModel.DataAnnotations
{
    public class KeyAttribute : Attribute {}
}
namespace System.ComponentModel.DataAnnotations.Schema
{
    public class ColumnAttribute : Attribute
    {
        public ColumnAttribute() {}
        public ColumnAttribute(string name) {}
        public string TypeName { get; set; }
    }
    public class NotMappedAttribute : Attribute {}
}
namespace Microsoft.EntityFrameworkCore
{
    using Microsoft.EntityFrameworkCore.Metadata.Builders;

    public class PrecisionAttribute : Attribute
    {
        public PrecisionAttribute(int precision) {}
        public PrecisionAttribute(int precision, int scale) {}
    }
    public class OwnedAttribute : Attribute {}
    [AttributeUsage(AttributeTargets.Class)]
    public class EntityTypeConfigurationAttribute : Attribute
    {
        public EntityTypeConfigurationAttribute(Type configurationType) {}
    }
    [AttributeUsage(AttributeTargets.Class)]
    public class EntityTypeConfigurationAttribute<TConfiguration, TEntity> : Attribute {}
    public class DbContextOptionsBuilder
    {
        public DbContextOptionsBuilder UseModel(Microsoft.EntityFrameworkCore.Metadata.IModel model) => this;
    }
    public class DbContext : IDisposable
    {
        public void Dispose() {}
        protected virtual void OnConfiguring(DbContextOptionsBuilder optionsBuilder) {}
        protected virtual void OnModelCreating(ModelBuilder modelBuilder) {}
        protected virtual void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) {}
    }
    public class DbSet<T> where T : class {}

    public interface IEntityTypeConfiguration<T> where T : class
    {
        void Configure(EntityTypeBuilder<T> builder);
    }

    public class ModelBuilder
    {
        public EntityTypeBuilder<T> Entity<T>() where T : class => new EntityTypeBuilder<T>();
        public ModelBuilder Entity<T>(Action<EntityTypeBuilder<T>> buildAction) where T : class => this;
        public ModelBuilder Entity<T>(Action<EntityTypeBuilder<T>> buildAction, object state) where T : class => this;
        public EntityTypeBuilder Entity(string name) => new EntityTypeBuilder();
        public EntityTypeBuilder Entity(string name, Action<EntityTypeBuilder> buildAction) => new EntityTypeBuilder();
        public EntityTypeBuilder Entity(Type type) => new EntityTypeBuilder();
        public PropertiesConfigurationBuilder<T> Properties<T>() => new PropertiesConfigurationBuilder<T>();
        public ModelBuilder HasDefaultSchema(string schema) => this;
        public void Ignore<T>() where T : class {}
        public void Ignore(Type type) {}
        public void Owned<T>() where T : class {}
        public void Owned(Type type) {}
        public void Ignore(string typeName) {}
        public void ApplyConfiguration<T>(IEntityTypeConfiguration<T> configuration) where T : class {}
        public void ApplyConfiguration<T>() where T : class {}
        public void ApplyConfigurationsFromAssembly(System.Reflection.Assembly assembly) {}
        public void ApplyConfigurationsFromAssembly(System.Reflection.Assembly assembly, Func<Type, bool> predicate) {}
        public Microsoft.EntityFrameworkCore.Metadata.IMutableModel Model => null;
    }

    public class ConventionsSetBuilder
    {
        public void Add(Func<object, object> convention) {}
    }

    public class ModelConfigurationBuilder
    {
        public ConventionsSetBuilder Conventions => new ConventionsSetBuilder();
        public PropertiesConfigurationBuilder<T> Properties<T>() => new PropertiesConfigurationBuilder<T>();
        public PropertiesConfigurationBuilder<object> Properties(Type type) => new PropertiesConfigurationBuilder<object>();
        public void IgnoreAny<T>() {}
        public void IgnoreAny(Type type) {}
    }

    public static class RelationalPropertyBuilderExtensions
    {
        public static PropertyBuilder HasColumnType(PropertyBuilder propertyBuilder, string typeName) => propertyBuilder;
        public static PropertyBuilder HasColumnName(this PropertyBuilder builder, string name) => builder;
        public static PropertyBuilder HasColumnOrder(this PropertyBuilder builder, int order) => builder;
    }

    public static class SqlServerPropertyBuilderExtensions
    {
        public static PropertyBuilder IsSparse(this PropertyBuilder builder, bool sparse = true) => builder;
    }
}

namespace Microsoft.EntityFrameworkCore.Metadata
{
    public interface IModel {}
    public interface IMutableModel
    {
        System.Collections.Generic.IEnumerable<IMutableEntityType> GetEntityTypes();
        IMutableEntityType FindEntityType(Type type);
    }
    public interface IMutableEntityType
    {
        string Name { get; }
        Type ClrType { get; }
        System.Collections.Generic.IEnumerable<IMutableProperty> GetProperties();
        IMutableProperty Property(string name);
        IMutableProperty FindProperty(string name);
    }
    public interface IMutableProperty
    {
        string Name { get; }
        void SetPrecision(int? precision);
        void SetScale(int? scale);
        void SetColumnType(string value);
        void SetValueConverter(object converter);
        void SetProviderClrType(Type type);
    }
}

namespace Microsoft.EntityFrameworkCore.Metadata.Builders
{
    public class PropertiesConfigurationBuilder<T>
    {
        public PropertiesConfigurationBuilder<T> HavePrecision(int precision, int scale) => this;
        public PropertiesConfigurationBuilder<T> HaveColumnType(string typeName) => this;
        public PropertiesConfigurationBuilder<T> HaveConversion<TConversion>() => this;
        public PropertiesConfigurationBuilder<T> SetPrecision(int precision) => this;
        public PropertiesConfigurationBuilder<T> SetScale(int scale) => this;
    }
    public class EntityTypeBuilder
    {
        public PropertyBuilder Property(string name) => new PropertyBuilder();
        public PropertyBuilder Property<TProperty>(string name) => new PropertyBuilder();
        public PropertyBuilder Property(Type type, string name) => new PropertyBuilder();
        public EntityTypeBuilder Ignore(string name) => this;
        public Microsoft.EntityFrameworkCore.Metadata.IMutableEntityType Metadata => null;
    }

    public class EntityTypeBuilder<T> : EntityTypeBuilder where T : class
    {
        public PropertyBuilder Property<TProperty>(System.Linq.Expressions.Expression<Func<T, TProperty>> expression) => new PropertyBuilder();
        public PropertyBuilder Property<TProperty>(string name) => new PropertyBuilder();
        public EntityTypeBuilder<T> Ignore(System.Linq.Expressions.Expression<Func<T, object>> expression) => this;
        public EntityTypeBuilder<T> HasBaseType(Type baseType) => this;
        public OwnedNavigationBuilder<T, TOwned> OwnsOne<TOwned>(System.Linq.Expressions.Expression<Func<T, TOwned>> navigation) => new OwnedNavigationBuilder<T, TOwned>();
        public EntityTypeBuilder<T> OwnsOne<TOwned>(System.Linq.Expressions.Expression<Func<T, TOwned>> navigation, Action<OwnedNavigationBuilder<T, TOwned>> buildAction) => this;
        public OwnedNavigationBuilder<T, object> OwnsOne(Type ownedType, string navigationName) => new OwnedNavigationBuilder<T, object>();
        public OwnedNavigationBuilder<T, TOwnedElement> OwnsMany<TOwnedElement>(System.Linq.Expressions.Expression<Func<T, System.Collections.Generic.IEnumerable<TOwnedElement>>> navigation) => new OwnedNavigationBuilder<T, TOwnedElement>();
        public EntityTypeBuilder<T> OwnsMany<TOwnedElement>(System.Linq.Expressions.Expression<Func<T, System.Collections.Generic.IEnumerable<TOwnedElement>>> navigation, Action<OwnedNavigationBuilder<T, TOwnedElement>> buildAction) => this;
    }

    public class OwnedNavigationBuilder<TOwner, TOwned>
    {
        public PropertyBuilder Property<TProperty>(System.Linq.Expressions.Expression<Func<TOwned, TProperty>> expression) => new PropertyBuilder();
        public OwnedNavigationBuilder<TOwner, TOwned> Ignore(System.Linq.Expressions.Expression<Func<TOwned, object>> expression) => this;
        public OwnedNavigationBuilder<TOwner, TNew> OwnsOne<TNew>(System.Linq.Expressions.Expression<Func<TOwned, TNew>> navigation) => new OwnedNavigationBuilder<TOwner, TNew>();
        public OwnedNavigationBuilder<TOwner, TNew> OwnsOne<TNew>(System.Linq.Expressions.Expression<Func<TOwned, TNew>> navigation, Action<OwnedNavigationBuilder<TOwner, TNew>> buildAction) => new OwnedNavigationBuilder<TOwner, TNew>();
        public OwnedNavigationBuilder<TOwner, TOwned> ToJson() => this;
        public OwnedNavigationBuilder<TOwner, TOwned> ToJson(string name) => this;
        public Microsoft.EntityFrameworkCore.Metadata.IMutableEntityType OwnedEntityType => null;
    }

    public class PropertyBuilder
    {
        public PropertyBuilder HasPrecision(int precision) => this;
        public PropertyBuilder HasPrecision(int precision, int scale) => this;
        public PropertyBuilder HasColumnType(string typeName) => this;
        public PropertyBuilder HasConversion<TConversion>() => this;
        public PropertyBuilder HasConversion(Type conversionType) => this;
        public PropertyBuilder HasMaxLength(int maxLength) => this;
        public PropertyBuilder IsRequired() => this;
        public PropertyBuilder HasDefaultValue(object value) => this;
        public PropertyBuilder HasAnnotation(string annotation, object value) => this;
        public Microsoft.EntityFrameworkCore.Metadata.IMutableProperty Metadata => null;
    }
}

namespace TestNamespace
{
    public partial class MyDbContext : Microsoft.EntityFrameworkCore.DbContext
    {";

    private const string MockEnd = @"
    }
}";

    private const string OrderEntity = @"
    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
";

    private const string OrderEntityMarked = @"
    public class Order
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }
";

    private const string MoneyEntity = @"
    public class Money
    {
        public decimal Amount { get; set; }
    }
";

    private const string MoneyEntityMarked = @"
    public class Money
    {
        public decimal {|LC049:Amount|} { get; set; }
    }
";

    private const string MoneyValueEntity = @"
    public class Money
    {
        public decimal Value { get; set; }
    }
";

    private const string MoneyValueEntityMarked = @"
    public class Money
    {
        public decimal {|LC049:Value|} { get; set; }
    }
";

    [Fact]
    public async Task TestCrime_DecimalPropertyNoConfig_ShouldTriggerLC049()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
    }

" + OrderEntityMarked + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_NullableDecimal_ShouldTriggerLC049()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal? {|LC049:Discount|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_MultipleDecimals_ShouldTriggerForEach()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
        public decimal {|LC049:Tax|} { get; set; }
        public string Name { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_PrecisionAttribute_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
    }

    public class Order
    {
        public int Id { get; set; }
        [Precision(18, 4)]
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_ColumnTypeName_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
    }

    public class Order
    {
        public int Id { get; set; }
        [Column(TypeName = ""decimal(18,4)"")]
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_ColumnWithoutTypeName_ShouldTriggerLC049()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
    }

    public class Order
    {
        public int Id { get; set; }
        [Column(""price"")]
        public decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_NotMapped_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
    }

    public class Order
    {
        public int Id { get; set; }
        [NotMapped]
        public decimal Computed { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_FluentHasPrecision_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(o => o.Price).HasPrecision(18, 4);
        }
    }

" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_FluentHasColumnType_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(o => o.Price).HasColumnType(""money"");
        }
    }

" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_FluentHasConversion_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(o => o.Price).HasConversion<double>();
        }
    }

" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_FluentIgnore_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Ignore(o => o.Computed);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Computed { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_StringBasedConfiguration_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity(""TestNamespace.Order"").Property(""Price"").HasPrecision(18, 4);
        }
    }

" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_EntityTypeConfiguration_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfiguration(new OrderConfiguration());
        }
    }

" + OrderEntity + @"

    public class OrderConfiguration : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.Property(o => o.Price).HasPrecision(18, 4);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_EntityTypeConfigurationIgnore_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfiguration(new OrderConfiguration());
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Computed { get; set; }
    }

    public class OrderConfiguration : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.Ignore(o => o.Computed);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_BuilderLocal_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var order = modelBuilder.Entity<Order>();
            order.Property(o => o.Price).HasPrecision(18, 4);
        }
    }

" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_ReassignedBuilderLocal_ConfiguresReachingEntity()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
        public DbSet<Other> Others { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            EntityTypeBuilder order = modelBuilder.Entity<Order>();
            order = modelBuilder.Entity<Other>();
            order.Property(""Price"").HasPrecision(18, 4);
        }
    }

" + OrderEntityMarked + @"

    public class Other
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_GlobalPropertiesConfiguration_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Properties<decimal>().HavePrecision(18, 4);
        }
    }

" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_ConfigureConventions_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            configurationBuilder.Properties<decimal>().HavePrecision(18, 4);
        }
    }

" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_OwnedTypeDecimal_ShouldTriggerLC049()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().OwnsOne(o => o.Address);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Address Address { get; set; }
    }

    public class Address
    {
        public string Street { get; set; }
        public decimal {|LC049:DeliveryFee|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_OwnedTypeConfigured_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().OwnsOne(o => o.Address,
                b => b.Property(a => a.DeliveryFee).HasPrecision(18, 4));
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Address Address { get; set; }
    }

    public class Address
    {
        public string Street { get; set; }
        public decimal DeliveryFee { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_OwnedAttributeDecimal_ShouldTriggerLC049()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
    }

    [Owned]
    public class Money
    {
        public decimal {|LC049:Amount|} { get; set; }
        public string Currency { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_DecimalOnNonEntity_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
    }

    public class Order
    {
        public int Id { get; set; }
    }

    public class NotAnEntity
    {
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_NoDbContext_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
    }

" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_GetOnlyDecimal_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Total { get; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_StaticDecimal_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
    }

    public class Order
    {
        public int Id { get; set; }
        public static decimal Rate { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_DoubleProperty_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
    }

    public class Order
    {
        public int Id { get; set; }
        public double Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_PrecisionOnOtherEntity_StillTriggers()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
        public DbSet<Other> Others { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Other>().Property(o => o.Price).HasPrecision(18, 4);
        }
    }

" + OrderEntityMarked + @"

    public class Other
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_DecimalPrimaryKey_ShouldTriggerLC049()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
    }

    public class Order
    {
        [Key]
        public decimal {|LC049:Id|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_NestedOwnsOne_StaysQuiet()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().OwnsOne(o => o.A,
                a => a.OwnsOne(x => x.B, b => b.Property(p => p.Price).HasPrecision(18, 4)));
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public A A { get; set; }
    }

    public class A
    {
        public B B { get; set; }
    }

    public class B
    {
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }
    [Fact]
    public async Task TestInnocent_ChainedOwnsOneProperty_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().OwnsOne(o => o.Total).Property(t => t.Value).HasPrecision(18, 4);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
    }

" + MoneyValueEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_ChainedOwnsOneUnconfigured_ShouldTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().OwnsOne(o => o.Total);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
    }

" + MoneyValueEntityMarked + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_PropertyBuilderLocal_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var price = modelBuilder.Entity<Order>().Property(o => o.Price);
            price.HasPrecision(18, 4);
        }
    }

" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_EntityLevelIgnore_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Ignore<Order>();
        }
    }

" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_OwnsManyElementDecimal_ShouldTriggerWhenUnconfigured()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().OwnsMany(o => o.Lines);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public System.Collections.Generic.List<Line> Lines { get; set; }
    }

    public class Line
    {
        public decimal {|LC049:Amount|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_OwnsManyConfigured_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().OwnsMany(o => o.Lines,
                b => b.Property(l => l.Amount).HasPrecision(18, 4));
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public System.Collections.Generic.List<Line> Lines { get; set; }
    }

    public class Line
    {
        public decimal Amount { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_SameOwnedTypeTwoNavigations_OneUnconfigured()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().OwnsOne(o => o.Subtotal,
                b => b.Property(m => m.Amount).HasPrecision(18, 4));
            modelBuilder.Entity<Order>().OwnsOne(o => o.Tax);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Subtotal { get; set; }
        public Money Tax { get; set; }
    }

" + MoneyEntityMarked + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_SameOwnedTypeBothNavigationsConfigured()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().OwnsOne(o => o.Subtotal,
                b => b.Property(m => m.Amount).HasPrecision(18, 4));
            modelBuilder.Entity<Order>().OwnsOne(o => o.Tax,
                b => b.Property(m => m.Amount).HasPrecision(18, 4));
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Subtotal { get; set; }
        public Money Tax { get; set; }
    }

" + MoneyEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_InheritedDecimalProperty_ShouldTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
    }

    public class BaseEntity
    {
        public decimal {|LC049:Price|} { get; set; }
    }

    public class Order : BaseEntity
    {
        public int Id { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_InheritedConfigureConventions_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
    }

    public class BaseDbContext : Microsoft.EntityFrameworkCore.DbContext
    {
        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            configurationBuilder.Properties<decimal>().HavePrecision(18, 4);
        }
    }

    public class DerivedDbContext : BaseDbContext
    {
        public DbSet<DerivedOrder> DerivedOrders { get; set; }
    }

    public class DerivedOrder
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_ExplicitInterfaceConfiguration_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfiguration(new OrderConfiguration());
        }
    }


" + OrderEntity + @"

    public class OrderConfiguration : IEntityTypeConfiguration<Order>
    {
        void IEntityTypeConfiguration<Order>.Configure(EntityTypeBuilder<Order> builder)
        {
            builder.Property(o => o.Price).HasPrecision(18, 4);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_SystemDecimalSpelling_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Properties<System.Decimal>().HavePrecision(18, 4);
        }
    }

        public class Order
        {
            public int Id { get; set; }
            public decimal Price { get; set; }
        }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }


    [Fact]
    public async Task TestInnocent_HaveConversionConvention_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            configurationBuilder.Properties<decimal>().HaveConversion<double>();
        }
    }

" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_PrivateDecimal_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
    }

    public class Order
    {
        public int Id { get; set; }
        private decimal Price { get; set; }
        internal decimal Tax { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_NotMappedOwnedNavigation_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
    }

    public class Order
    {
        public int Id { get; set; }
        [NotMapped]
        public Money Total { get; set; }
    }

    [Owned]
" + MoneyEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_SameNamedTypeDifferentNamespace_OnlyConfiguredQuiet()
    {
        var test = Usings + Mocks + @"
        public DbSet<NsA.Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<NsB.Order>().Property(o => o.Price).HasPrecision(18, 4);
        }
    }
}

namespace NsA
{
" + OrderEntityMarked + @"
}

namespace NsB
{
" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_DerivedContextOverridesWithoutBase_StillTriggers()
    {
        var test = Usings + Mocks + @"
    }

    public class BaseDbContext : Microsoft.EntityFrameworkCore.DbContext
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(o => o.Price).HasPrecision(18, 4);
        }
    }

    public class DerivedDbContext : BaseDbContext
    {
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
        }
    }

" + OrderEntityMarked + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }
    [Fact]
    public async Task TestInnocent_OwnedBuilderLocal_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var total = modelBuilder.Entity<Order>().OwnsOne(o => o.Total);
            total.Property(m => m.Amount).HasPrecision(18, 4);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
    }

" + MoneyEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_OwnedBuilderLocalUnconfigured_ShouldTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var order = modelBuilder.Entity<Order>();
            order.OwnsOne(o => o.Total);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
    }

" + MoneyEntityMarked + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_SameNamedLocalsInSiblingBlocks()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
        public DbSet<Other> Others { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            {
                var entity = modelBuilder.Entity<Order>();
                entity.Property(o => o.Price).HasPrecision(18, 4);
            }
            {
                var entity = modelBuilder.Entity<Other>();
                entity.Property(o => o.Price).HasPrecision(18, 4);
            }
        }
    }

" + OrderEntity + @"

    public class Other
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_BaseEntityConfiguration_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<BaseEntity>().Property(b => b.Price).HasPrecision(18, 4);
        }
    }

    public class BaseEntity
    {
        public decimal Price { get; set; }
    }

    public class Order : BaseEntity
    {
        public int Id { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_InheritedDbSetConfiguredInDerived_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
    }

    public abstract class BaseDbContext : Microsoft.EntityFrameworkCore.DbContext
    {
        public DbSet<Order> Orders { get; set; }
    }

    public class DerivedDbContext : BaseDbContext
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(o => o.Price).HasPrecision(18, 4);
        }
    }

" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_InheritedDbSetUnconfiguredInDerived_ShouldTrigger()
    {
        var test = Usings + Mocks + @"
    }

    public abstract class BaseDbContext : Microsoft.EntityFrameworkCore.DbContext
    {
        public DbSet<Order> Orders { get; set; }
    }

    public class DerivedDbContext : BaseDbContext
    {
    }

" + OrderEntityMarked + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_ClassLevelNotMapped_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
    }

    [NotMapped]
" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_IgnoredOwnerOwnedNavigation_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Ignore<Order>();
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
    }

    [Owned]
" + MoneyEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }
    [Fact]
    public async Task TestCrime_UnappliedEntityTypeConfiguration_StillTriggers()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
    }

" + OrderEntityMarked + @"

    public class OrderConfiguration : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.Property(o => o.Price).HasPrecision(18, 4);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_ApplyConfigurationGeneric_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfiguration<OrderConfiguration>();
        }
    }

" + OrderEntity + @"

    public class OrderConfiguration : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.Property(o => o.Price).HasPrecision(18, 4);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_ApplyConfigurationsFromAssembly_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(Order).Assembly);
        }
    }

" + OrderEntity + @"

    public class OrderConfiguration : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.Property(o => o.Price).HasPrecision(18, 4);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_EntityBuilderCallback_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>(b => b.Property(o => o.Price).HasPrecision(18, 4));
        }
    }

" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_EntityBuilderCallbackForOtherEntity_StillTriggers()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
        public DbSet<Other> Others { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Other>(b => b.Property(o => o.Price).HasPrecision(18, 4));
        }
    }

" + OrderEntityMarked + @"

    public class Other
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_NullableConventionDoesNotCoverNonNullable()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Properties<decimal?>().HavePrecision(18, 4);
        }
    }

" + OrderEntityMarked + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_NullableConventionCoversNullable()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Properties<decimal?>().HavePrecision(18, 4);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal? Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_InheritedOwnedNavigation_ShouldTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
    }

    public class BaseOrder
    {
        public Money Total { get; set; }
    }

    public class Order : BaseOrder
    {
        public int Id { get; set; }
    }

    [Owned]
" + MoneyEntityMarked + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_NotMappedOwnerOwnedNavigation_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
    }

    [NotMapped]
    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
    }

    [Owned]
" + MoneyEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }
    [Fact]
    public async Task TestInnocent_DecimalConventionCoversNullable()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Properties<decimal>().HavePrecision(18, 4);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal? Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_ApplyConfigurationWithEntityTypeArg_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfiguration<Order>(new OrderConfiguration());
        }
    }

" + OrderEntity + @"

    public class OrderConfiguration : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.Property(o => o.Price).HasPrecision(18, 4);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_AssemblyPredicateExcludesConfig_StillTriggers()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(MyDbContext).Assembly,
                t => t == typeof(OtherConfiguration));
        }
    }

" + OrderEntityMarked + @"

    public class OrderConfiguration : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.Property(o => o.Price).HasPrecision(18, 4);
        }
    }

    public class OtherConfiguration : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_ForeignAssemblyDoesNotApplyLocalConfig()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(System.Uri).Assembly);
        }
    }

" + OrderEntityMarked + @"

    public class OrderConfiguration : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.Property(o => o.Price).HasPrecision(18, 4);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_OwnsOneInsideEntityCallback_ShouldTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>(b => b.OwnsOne(o => o.Total));
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
    }

" + MoneyEntityMarked + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_OwnsManyIEnumerable_ShouldTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().OwnsMany(o => o.Lines);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public System.Collections.Generic.IEnumerable<Line> Lines { get; set; }
    }

    public class Line
    {
        public decimal {|LC049:Amount|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }
    [Fact]
    public async Task TestInnocent_OverrideInheritsPrecisionAttribute()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
    }

    public class BaseEntity
    {
        [Precision(18, 4)]
        public virtual decimal Price { get; set; }
    }

    public class Order : BaseEntity
    {
        public int Id { get; set; }
        public override decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_AssemblyPredicateExclusion_StillTriggers()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(MyDbContext).Assembly,
                t => t != typeof(OrderConfiguration));
        }
    }

" + OrderEntityMarked + @"

    public class OrderConfiguration : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.Property(o => o.Price).HasPrecision(18, 4);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_AssemblyScanSkipsNonInstantiableConfig()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(MyDbContext).Assembly);
        }
    }

" + OrderEntityMarked + @"

    public class OrderConfiguration : IEntityTypeConfiguration<Order>
    {
        public OrderConfiguration(int value) {}

        public void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.Property(o => o.Price).HasPrecision(18, 4);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_InterfaceTypedConfigLocal_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            IEntityTypeConfiguration<Order> config = new OrderConfiguration();
            modelBuilder.ApplyConfiguration(config);
        }
    }

" + OrderEntity + @"

    public class OrderConfiguration : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.Property(o => o.Price).HasPrecision(18, 4);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_ConstructedGenericConfig_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfiguration(new PriceConfiguration<Order>());
        }
    }

" + OrderEntity + @"

    public class PriceConfiguration<T> : IEntityTypeConfiguration<T> where T : class
    {
        public void Configure(EntityTypeBuilder<T> builder)
        {
            builder.Property(""Price"").HasPrecision(18, 4);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_DerivedConfigCoversBaseProperty()
    {
        var test = Usings + Mocks + @"
        public DbSet<BaseOrder> BaseOrders { get; set; }
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(o => o.Price).HasPrecision(18, 4);
        }
    }

    public class BaseOrder
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }

    public class Order : BaseOrder
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_BaseOwnsOneCoversDerivedNavigation()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<BaseOrder>().OwnsOne(o => o.Total,
                b => b.Property(m => m.Amount).HasPrecision(18, 4));
        }
    }

    public class BaseOrder
    {
        public Money Total { get; set; }
    }

    public class Order : BaseOrder
    {
        public int Id { get; set; }
    }

" + MoneyEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_NestedOwnsOneStaysAmbiguous()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().OwnsOne(o => o.A,
                a => a.OwnsOne(x => x.B, b => b.Property(p => p.Price).HasPrecision(18, 4)));
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public A A { get; set; }
    }

    [Owned]
    public class A
    {
        public B B { get; set; }
    }

    [Owned]
    public class B
    {
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }
    [Fact]
    public async Task TestInnocent_EntityTypeConfigurationAttribute_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
    }

    [EntityTypeConfiguration(typeof(OrderConfiguration))]
" + OrderEntity + @"

    public class OrderConfiguration : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.Property(o => o.Price).HasPrecision(18, 4);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_OwnsOneCallbackThenOwnerProperty_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>()
                .OwnsOne(o => o.Total, b => b.Property(m => m.Amount).HasPrecision(18, 4))
                .Property(o => o.Price)
                .HasPrecision(18, 4);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
        public decimal Price { get; set; }
    }

" + MoneyEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_UnmappedBaseSiblingsDoNotShareConfig()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
        public DbSet<Invoice> Invoices { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(o => o.Price).HasPrecision(18, 4);
        }
    }

    public class PricedEntity
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }

    public class Order : PricedEntity
    {
    }

    public class Invoice : PricedEntity
    {
        public new decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_ReassignedConfigLocal_UsesReachingAssignment()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            IEntityTypeConfiguration<Order> config = new EmptyConfiguration();
            config = new OrderConfiguration();
            modelBuilder.ApplyConfiguration(config);
        }
    }

" + OrderEntity + @"

    public class OrderConfiguration : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.Property(o => o.Price).HasPrecision(18, 4);
        }
    }

    public class EmptyConfiguration : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_TwoFilteredScansUnionExclusions()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(MyDbContext).Assembly,
                t => t != typeof(OrderConfiguration));
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(MyDbContext).Assembly,
                t => t != typeof(OtherConfiguration));
        }
    }

" + OrderEntity + @"

    public class OrderConfiguration : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.Property(o => o.Price).HasPrecision(18, 4);
        }
    }

    public class OtherConfiguration : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_InheritedIgnoreOnOwnedNavigation_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<BaseOrder>().Ignore(b => b.Total);
        }
    }

    public class BaseOrder
    {
        public Money Total { get; set; }
    }

    public class Order : BaseOrder
    {
        public int Id { get; set; }
    }

    [Owned]
" + MoneyEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_ReassignedBuilderLocalDependent_StillTriggers()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
        public DbSet<Other> Others { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            EntityTypeBuilder b = modelBuilder.Entity<Order>();
            b = modelBuilder.Entity<Other>();
            var p = b.Property(""Price"");
            p.HasPrecision(18, 4);
        }
    }

" + OrderEntityMarked + @"

    public class Other
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_ApplyConfigurationOnDifferentModelBuilder_ShouldTrigger()
    {
        // OuterConfiguration applies OrderConfiguration to a throwaway ModelBuilder,
        // not the context's model — Price is still unconfigured.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfiguration(new OuterConfiguration());
        }
    }

" + OrderEntityMarked + @"

    public class OuterConfiguration : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
            new ModelBuilder().ApplyConfiguration(new OrderConfiguration());
        }
    }

    public class OrderConfiguration : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.Property(o => o.Price).HasPrecision(18, 4);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_InternalCtorConfigViaAssembly_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(MyDbContext).Assembly);
        }
    }

" + OrderEntity + @"

    public class OrderConfiguration : IEntityTypeConfiguration<Order>
    {
        internal OrderConfiguration() {}

        public void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.Property(o => o.Price).HasPrecision(18, 4);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_ReassignedBuilderLocal_UsesReachingAssignment()
    {
        // b configures Order before being reassigned to Invoice's builder; the
        // HasPrecision call must bind to Order, not Invoice.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
        public DbSet<Invoice> Invoices { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            EntityTypeBuilder b = modelBuilder.Entity<Order>();
            b.Property(""Price"").HasPrecision(18, 4);
            b = modelBuilder.Entity<Invoice>();
        }
    }

" + OrderEntity + @"

    public class Invoice
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_PredicateSelectedAbstractConfig_ShouldTrigger()
    {
        // The predicate names an abstract configuration; EF cannot instantiate it,
        // so nothing is applied.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfigurationsFromAssembly(
                typeof(MyDbContext).Assembly,
                t => t == typeof(AbstractOrderConfiguration));
        }
    }

" + OrderEntityMarked + @"

    public abstract class AbstractOrderConfiguration : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.Property(o => o.Price).HasPrecision(18, 4);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_ApplyConfigurationsFromAssemblyOnDifferentBuilder_ShouldTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            new ModelBuilder().ApplyConfigurationsFromAssembly(typeof(MyDbContext).Assembly);
        }
    }

" + OrderEntityMarked + @"

    public class OrderConfiguration : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.Property(o => o.Price).HasPrecision(18, 4);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_PropertiesConventionOnDifferentBuilder_ShouldTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            new ModelBuilder().Properties<decimal>().HavePrecision(18, 4);
        }
    }

" + OrderEntityMarked + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_ModelBuilderAliasLocal_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var mb = modelBuilder;
            mb.ApplyConfiguration(new OrderConfiguration());
        }
    }

" + OrderEntity + @"

    public class OrderConfiguration : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.Property(o => o.Price).HasPrecision(18, 4);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_UninvokedLocalFunction_ShouldTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            void Configure()
            {
                modelBuilder.Entity<Order>().Property(o => o.Price).HasPrecision(18, 4);
            }
        }
    }

" + OrderEntityMarked + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_InvokedLocalFunction_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            Configure();

            void Configure()
            {
                modelBuilder.Entity<Order>().Property(o => o.Price).HasPrecision(18, 4);
            }
        }
    }

" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_OverriddenConfigure_ShouldNotTrigger()
    {
        // The derived override is what EF invokes; its precision must count even
        // though the interface implementation resolves to the base member.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfiguration(new DerivedConfiguration());
        }
    }

" + OrderEntity + @"

    public class BaseConfiguration : IEntityTypeConfiguration<Order>
    {
        public virtual void Configure(EntityTypeBuilder<Order> builder)
        {
        }
    }

    public class DerivedConfiguration : BaseConfiguration
    {
        public override void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.Property(o => o.Price).HasPrecision(18, 4);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_EmptyOverrideHidesBaseConfigure_ShouldTrigger()
    {
        // The empty override is what EF invokes; the base precision never runs.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfiguration(new DerivedConfiguration());
        }
    }

" + OrderEntityMarked + @"

    public class BaseConfiguration : IEntityTypeConfiguration<Order>
    {
        public virtual void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.Property(o => o.Price).HasPrecision(18, 4);
        }
    }

    public class DerivedConfiguration : BaseConfiguration
    {
        public override void Configure(EntityTypeBuilder<Order> builder)
        {
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_OwnsOneChainOnEntityLocal_ShouldNotTrigger()
    {
        // order.OwnsOne(...).Property(...) configures the owned Money.Amount, not
        // an Order property — the chain's OwnsOne must win over the root local.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var order = modelBuilder.Entity<Order>();
            order.OwnsOne(o => o.Total).Property(m => m.Amount).HasPrecision(18, 4);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
    }

" + MoneyEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_ConfigurationHelperMethod_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            ConfigurePrice(modelBuilder);
        }

        private void ConfigurePrice(ModelBuilder mb)
        {
            mb.Entity<Order>().Property(o => o.Price).HasPrecision(18, 4);
        }
    }

" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_ConventionBuilderLocal_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            var decimals = configurationBuilder.Properties<decimal>();
            decimals.HavePrecision(18, 4);
        }
    }

" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_IgnoreTypeOf_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Ignore(typeof(Order));
        }
    }

" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_PropertyOnDifferentModelBuilder_ShouldTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            new ModelBuilder().Entity<Order>().Property(o => o.Price).HasPrecision(18, 4);
        }
    }

" + OrderEntityMarked + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_CallbackInsideUninvokedLocalFunction_ShouldTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            void Configure()
            {
                modelBuilder.Entity<Order>(b => b.Property(o => o.Price).HasPrecision(18, 4));
            }
        }
    }

" + OrderEntityMarked + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_DeadAssignmentDoesNotRetargetLocal_ShouldTrigger()
    {
        // The assignment inside the uninvoked local function cannot reach the live
        // HasPrecision call; prop still targets Price, so Tax stays unconfigured.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var prop = modelBuilder.Entity<Order>().Property(o => o.Price);

            void Dead()
            {
                prop = modelBuilder.Entity<Order>().Property(o => o.Tax);
            }

            prop.HasPrecision(18, 4);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
        public decimal {|LC049:Tax|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_EscapedKeywordProperty_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(o => o.@default).HasPrecision(18, 4);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal @default { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_PrivateGetterProperty_ShouldNotTrigger()
    {
        // EF convention discovery requires a public getter; no column is mapped.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { private get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_ExtensionMethodHelper_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ConfigurePrices();
        }
    }

    public static class ModelBuilderExtensions
    {
        public static void ConfigurePrices(this ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(o => o.Price).HasPrecision(18, 4);
        }
    }

" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_ConstantPropertyName_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        private const string PriceName = nameof(Order.Price);

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(PriceName).HasPrecision(18, 4);
        }
    }

" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_EntityBuilderIgnoreStringIsPropertyLevel_ShouldTrigger()
    {
        // order.Ignore(""Price"") ignores Order.Price; it must not be read as an
        // entity-level ignore of a CLR type named Price.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
        public DbSet<Price> Prices { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var order = modelBuilder.Entity<Order>();
            order.Ignore(""Price"");
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }

    public class Price
    {
        public int Id { get; set; }
        public decimal {|LC049:Amount|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_EntityTypeOfArgument_ShouldTrigger()
    {
        // Entity(typeof(Tax)) configures Tax.Price; Order.Price stays unconfigured.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
        public DbSet<Tax> Taxes { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity(typeof(Tax)).Property(""Price"").HasPrecision(18, 4);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }

    public class Tax
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_EntityShortNameIsSharedType_ShouldTrigger()
    {
        // Entity(""Order"") names a shared-type entity; it does not configure the
        // CLR type TestNamespace.Order.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity(""Order"").Property(""Price"").HasPrecision(18, 4);
        }
    }

" + OrderEntityMarked + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_EntityExactNameBindsClrType_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity(""TestNamespace.Order"").Property(""Price"").HasPrecision(18, 4);
        }
    }

" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_FluentModelBuilderAlias_ShouldNotTrigger()
    {
        // HasDefaultSchema returns the same ModelBuilder; the alias keeps provenance.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var mb = modelBuilder.HasDefaultSchema(""sales"");
            mb.Entity<Order>().Property(o => o.Price).HasPrecision(18, 4);
        }
    }

" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_CapturedBuilderSurvivesModelReassignment_ShouldNotTrigger()
    {
        // price was captured from modelBuilder before the reassignment; the
        // HasPrecision call still configures Order.Price.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var mb = modelBuilder;
            var price = mb.Entity<Order>().Property(o => o.Price);
            mb = new ModelBuilder();
            price.HasPrecision(18, 4);
        }
    }

" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_ChainedIgnoreStringIsPropertyLevel_ShouldNotTrigger()
    {
        // Entity<Order>().Ignore(""Price"") ignores the property even though a CLR
        // type named Price exists; Price.Amount is still unconfigured.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
        public DbSet<Price> Prices { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Ignore(""Price"");
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }

    public class Price
    {
        public int Id { get; set; }
        public decimal {|LC049:Amount|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_SharedHelperPerEntity_ShouldNotTrigger()
    {
        // The same helper configures both entities; each call must be scanned with
        // its own entity context.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
        public DbSet<Invoice> Invoices { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            Configure(modelBuilder.Entity<Order>());
            Configure(modelBuilder.Entity<Invoice>());
        }

        private void Configure(EntityTypeBuilder builder)
        {
            builder.Property(""Price"").HasPrecision(18, 4);
        }
    }

" + OrderEntity + @"

    public class Invoice
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_CallbackOnDifferentModelBuilder_ShouldTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            new ModelBuilder().Entity<Order>(b => b.Property(o => o.Price).HasPrecision(18, 4));
        }
    }

" + OrderEntityMarked + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_GenericEntityTypeConfigurationAttribute_ShouldNotTrigger()
    {
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
    }

    [EntityTypeConfiguration<OrderConfiguration, Order>]
    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }

    public class OrderConfiguration : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.Property(o => o.Price).HasPrecision(18, 4);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_OwnedTypeConfigurationAttribute_ShouldNotTrigger()
    {
        // The owned type's own [EntityTypeConfiguration] applies automatically.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().OwnsOne(o => o.Total);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
    }

    [Owned]
    [EntityTypeConfiguration(typeof(MoneyConfiguration))]
    public class Money
    {
        public decimal Amount { get; set; }
    }

    public class MoneyConfiguration : IEntityTypeConfiguration<Money>
    {
        public void Configure(EntityTypeBuilder<Money> builder)
        {
            builder.Property(m => m.Amount).HasPrecision(18, 4);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_EntityMethodGroupCallback_ShouldNotTrigger()
    {
        // Entity<Order>(ConfigureOrder) passes a method group, not a lambda; the
        // referenced method still configures the entity.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>(ConfigureOrder);
        }

        private static void ConfigureOrder(EntityTypeBuilder<Order> builder)
        {
            builder.Property(o => o.Price).HasPrecision(18, 4);
        }
    }

" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_OwnsOneMethodGroupCallback_ShouldNotTrigger()
    {
        // OwnsOne(o => o.Total, ConfigureTotal) passes a method group configuring
        // the owned type.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().OwnsOne(o => o.Total, ConfigureTotal);
        }

        private static void ConfigureTotal(OwnedNavigationBuilder<Order, Money> builder)
        {
            builder.Property(m => m.Amount).HasPrecision(18, 4);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
    }

" + MoneyEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_MultiBuilderHelperConfiguresOnlyItsParameter_ShouldTrigger()
    {
        // Configure(order, invoice) configures only the invoice builder; the order
        // builder's Price stays unconfigured.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
        public DbSet<Invoice> Invoices { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var order = modelBuilder.Entity<Order>();
            var invoice = modelBuilder.Entity<Invoice>();
            Configure(order, invoice);
        }

        private static void Configure(EntityTypeBuilder<Order> order, EntityTypeBuilder<Invoice> invoice)
        {
            invoice.Property(i => i.Total).HasPrecision(18, 4);
        }
    }

" + OrderEntityMarked + @"

    public class Invoice
    {
        public int Id { get; set; }
        public decimal Total { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_MultiBuilderHelperPerParameter_ShouldNotTrigger()
    {
        // Each parameter keeps its own entity context inside the shared helper.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
        public DbSet<Invoice> Invoices { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var order = modelBuilder.Entity<Order>();
            var invoice = modelBuilder.Entity<Invoice>();
            Configure(order, invoice);
        }

        private static void Configure(EntityTypeBuilder<Order> order, EntityTypeBuilder<Invoice> invoice)
        {
            order.Property(o => o.Price).HasPrecision(18, 4);
            invoice.Property(i => i.Total).HasPrecision(18, 4);
        }
    }

" + OrderEntity + @"

    public class Invoice
    {
        public int Id { get; set; }
        public decimal Total { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_EntityChainInsideOwnsOneCallback_ShouldNotTrigger()
    {
        // An explicit Entity<Invoice>() receiver chain inside an OwnsOne callback
        // still configures Invoice, not the owned type.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
        public DbSet<Invoice> Invoices { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().OwnsOne(o => o.Total,
                b => modelBuilder.Entity<Invoice>().Property(i => i.Total).HasPrecision(18, 4));
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
    }

    public class Invoice
    {
        public int Id { get; set; }
        public decimal Total { get; set; }
    }

" + MoneyEntityMarked + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_OwnsOneTypeAndNameOverload_ShouldTrigger()
    {
        // OwnsOne(typeof(Money), ""Total"") is the named overload, not a callback —
        // the owned type's decimals still need precision.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().OwnsOne(typeof(Money), ""Total"");
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
    }

" + MoneyEntityMarked + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_ParenthesizedLambdaParameter_ShouldNotTrigger()
    {
        // (b) => ... binds the callback parameter through the parameter list.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>((b) => b.Property(o => o.Price).HasPrecision(18, 4));
        }
    }

" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_LambdaStoredInLocal_ShouldNotTrigger()
    {
        // A callback stored in a local still runs when passed to Entity<T>.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            Action<EntityTypeBuilder<Order>> configure = b => b.Property(o => o.Price).HasPrecision(18, 4);
            modelBuilder.Entity<Order>(configure);
        }
    }

" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_ConfigureConventionsNonGenericProperties_ShouldNotTrigger()
    {
        // Properties(typeof(decimal)) is the non-generic convention overload.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            configurationBuilder.Properties(typeof(decimal)).HavePrecision(18, 4);
        }
    }

" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_OpenGenericConfigurationSkippedByAssemblyScan_ShouldTrigger()
    {
        // EF Core skips open generic IEntityTypeConfiguration types during
        // ApplyConfigurationsFromAssembly; Order.Price stays unconfigured.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(MyDbContext).Assembly);
        }
    }

" + OrderEntityMarked + @"

    public class GenericOrderConfiguration<T> : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.Property(o => o.Price).HasPrecision(18, 4);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_LocalFunctionWithBuilderParameter_ShouldNotTrigger()
    {
        // An invoked local function configures the entity through its parameter.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            Configure(modelBuilder.Entity<Order>());

            void Configure(EntityTypeBuilder<Order> builder)
            {
                builder.Property(o => o.Price).HasPrecision(18, 4);
            }
        }
    }

" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_LocalFunctionConfiguresWrongEntity_ShouldTrigger()
    {
        // The local function binds Invoice, not Order — Order.Price stays
        // unconfigured and must not be hidden by an ambiguous same-name record.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
        public DbSet<Invoice> Invoices { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            Configure(modelBuilder.Entity<Invoice>());

            void Configure(EntityTypeBuilder<Invoice> builder)
            {
                builder.Property(i => i.Price).HasPrecision(18, 4);
            }
        }
    }

" + OrderEntityMarked + @"

    public class Invoice
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_ReassignedModelBuilderParameter_ShouldTrigger()
    {
        // Reassigning the parameter to a new ModelBuilder detaches it from the
        // model being configured; the precision call configures nothing here.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder = new ModelBuilder();
            modelBuilder.Entity<Order>().Property(o => o.Price).HasPrecision(18, 4);
        }
    }

" + OrderEntityMarked + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_StaticExtensionCall_ShouldNotTrigger()
    {
        // RelationalPropertyBuilderExtensions.HasColumnType(builder, ...) carries
        // the builder in the first argument.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            RelationalPropertyBuilderExtensions.HasColumnType(
                modelBuilder.Entity<Order>().Property(o => o.Price), ""decimal(18,4)"");
        }
    }

" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_OwnsOneCallbackConfiguresOwnerParameter_ShouldNotTrigger()
    {
        // Inside the OwnsOne callback the captured `order` parameter still
        // configures Order.Price, not the owned type.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>(order =>
                order.OwnsOne(o => o.Total,
                    owned => order.Property(o => o.Price).HasPrecision(18, 4)));
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
        public Money Total { get; set; }
    }

" + MoneyEntityMarked + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_PropertyBuilderExtensionReceiver_ShouldNotTrigger()
    {
        // builder.Property(o => o.Price).ConfigureMoney() configures Price even
        // though the extension's parameter is a PropertyBuilder.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(o => o.Price).ConfigureMoney();
        }
    }

    public static class PropertyBuilderExtensions
    {
        public static void ConfigureMoney(this PropertyBuilder builder)
        {
            builder.HasPrecision(18, 4);
        }
    }

" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_StaticExtensionCallWithLocal_ShouldNotTrigger()
    {
        // A property-builder local passed to a static extension call still
        // configures the property.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var price = modelBuilder.Entity<Order>().Property(o => o.Price);
            RelationalPropertyBuilderExtensions.HasColumnType(price, ""decimal(18,4)"");
        }
    }

" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_MethodGroupCallbackOnUnrelatedBuilder_ShouldTrigger()
    {
        // new ModelBuilder().Entity<Order>(ConfigureOrder) configures a different
        // model; the real context's Order.Price stays unconfigured.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var other = new ModelBuilder();
            other.Entity<Order>(ConfigureOrder);
        }

        private static void ConfigureOrder(EntityTypeBuilder<Order> builder)
        {
            builder.Property(o => o.Price).HasPrecision(18, 4);
        }
    }

" + OrderEntityMarked + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_HelperWithUnrelatedBuilderArgument_ShouldTrigger()
    {
        // Configure(modelBuilder, new ModelBuilder()): the second parameter is
        // unrooted, so configuring through it suppresses nothing.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            Configure(modelBuilder, new ModelBuilder());
        }

        private static void Configure(ModelBuilder real, ModelBuilder fake)
        {
            fake.Entity<Order>().Property(o => o.Price).HasPrecision(18, 4);
        }
    }

" + OrderEntityMarked + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_OnModelCreatingOverloadBeforeOverride_ShouldNotTrigger()
    {
        // A parameterless OnModelCreating() overload must not shadow the real
        // EF override during scanning.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected void OnModelCreating()
        {
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(o => o.Price).HasPrecision(18, 4);
        }
    }

" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_OverriddenPropertyConfiguredOnBase_ShouldNotTrigger()
    {
        // Entity<BaseOrder>().Property(b => b.Price) configures the column the
        // Order.Price override maps to.
        var test = Usings + Mocks + @"
        public DbSet<BaseOrder> BaseOrders { get; set; }
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<BaseOrder>().Property(b => b.Price).HasPrecision(18, 4);
        }
    }

    public class BaseOrder
    {
        public int Id { get; set; }
        public virtual decimal Price { get; set; }
    }

    public class Order : BaseOrder
    {
        public override decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_GetterOnlyOwnedNavigation_ShouldNotTrigger()
    {
        // EF does not map a getter-only [Owned] reference navigation by convention.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Computed => new Money();
    }

    [Owned]
    public class Money
    {
        public decimal Amount { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_VirtualHelperOverride_ShouldNotTrigger()
    {
        // A concrete context inheriting OnModelCreating runs its own override of
        // the virtual helper, not the base declaration.
        var test = Usings + Mocks + @"
    }

    public class ConcreteContext : BaseContext
    {
        public DbSet<Order> Orders { get; set; }

        protected override void ConfigureOrder(EntityTypeBuilder<Order> builder)
        {
            builder.Property(o => o.Price).HasPrecision(18, 4);
        }
    }

    public abstract class BaseContext : DbContext
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            ConfigureOrder(modelBuilder.Entity<Order>());
        }

        protected virtual void ConfigureOrder(EntityTypeBuilder<Order> builder)
        {
        }
    }

" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_MultiInterfaceConfigurationSelectsOneEntity_ShouldTrigger()
    {
        // ApplyConfiguration<Order>(new Combined()) runs only the Order
        // implementation; Invoice.Price stays unconfigured.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
        public DbSet<Invoice> Invoices { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfiguration<Order>(new CombinedConfiguration());
        }
    }

" + OrderEntity + @"

    public class Invoice
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }

    public class CombinedConfiguration : IEntityTypeConfiguration<Order>, IEntityTypeConfiguration<Invoice>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.Property(o => o.Price).HasPrecision(18, 4);
        }

        public void Configure(EntityTypeBuilder<Invoice> builder)
        {
            builder.Property(i => i.Price).HasPrecision(18, 4);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_GenericHelperParameterBinding_ShouldNotTrigger()
    {
        // Generic helper parameters bind to the declaration symbols, so each
        // argument's entity context reaches the helper body.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
        public DbSet<Invoice> Invoices { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            Configure<Order, Invoice>(modelBuilder.Entity<Order>(), modelBuilder.Entity<Invoice>());
        }

        private static void Configure<T1, T2>(EntityTypeBuilder<T1> first, EntityTypeBuilder<T2> second)
            where T1 : class
            where T2 : class
        {
            first.Property(""Price"").HasPrecision(18, 4);
            second.Property(""Total"").HasPrecision(18, 4);
        }
    }

" + OrderEntity + @"

    public class Invoice
    {
        public int Id { get; set; }
        public decimal Total { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_OwnedBuilderHelperArgument_ShouldNotTrigger()
    {
        // Passing the OwnedNavigationBuilder to a helper keeps the owned context:
        // b.Property(m => m.Amount) configures Order.Total.Amount.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().OwnsOne(o => o.Total, b => ConfigureMoney(b));
        }

        private static void ConfigureMoney(OwnedNavigationBuilder<Order, Money> builder)
        {
            builder.Property(m => m.Amount).HasPrecision(18, 4);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
    }

" + MoneyEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_StaticExtensionOnForeignBuilder_ShouldTrigger()
    {
        // HasColumnType on another model's builder configures nothing here.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var other = new ModelBuilder();
            RelationalPropertyBuilderExtensions.HasColumnType(
                other.Entity<Order>().Property(o => o.Price), ""decimal(18,4)"");
        }
    }

" + OrderEntityMarked + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_NestedOwnsOneLambdaParameter_ShouldNotTrigger()
    {
        // Inside a nested OwnsOne lambda the parameter targets the intermediate
        // owned type; recording it as Order|B|Price would mis-key the mapping.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().OwnsOne(o => o.A,
                a => a.OwnsOne(x => x.B, b => b.Property(p => p.Price).HasPrecision(18, 4)));
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public LevelA A { get; set; }
    }

    [Owned]
    public class LevelA
    {
        public LevelB B { get; set; }
    }

    [Owned]
    public class LevelB
    {
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_IgnoreAnyDecimal_ShouldNotTrigger()
    {
        // configurationBuilder.IgnoreAny<decimal>() removes decimal from
        // convention mapping; no implicit column exists to warn about.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            configurationBuilder.IgnoreAny<decimal>();
        }
    }
" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_SetPrecisionConvention_ShouldNotTrigger()
    {
        // SetPrecision/SetScale on Properties<decimal>() configure the convention
        // just like HavePrecision.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            configurationBuilder.Properties<decimal>().SetPrecision(18).SetScale(4);
        }
    }
" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_ConventionBuilderHelperParameter_ShouldNotTrigger()
    {
        // A convention builder passed into a helper keeps its convention target.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            ConfigureDecimals(configurationBuilder.Properties<decimal>());
        }

        private static void ConfigureDecimals(PropertiesConfigurationBuilder<decimal> builder)
        {
            builder.HavePrecision(18, 4);
        }
    }
" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_PartialHelperImplementation_ShouldNotTrigger()
    {
        // A partial method's implementation part carries the configuration; the
        // definition part has no body.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            Configure(modelBuilder);
        }

        partial void Configure(ModelBuilder modelBuilder);
    }

    public partial class MyDbContext
    {
        partial void Configure(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(o => o.Price).HasPrecision(18, 4);
        }
    }
" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_BaseCallSkipsVirtualDispatch_ShouldTrigger()
    {
        // base.Configure bypasses virtual dispatch: the base implementation runs,
        // not the override that configures precision.
        var test = Usings + Mocks + @"
    }

    public class ConcreteContext : BaseContext
    {
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.Configure(modelBuilder);
        }

        protected override void Configure(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(o => o.Price).HasPrecision(18, 4);
        }
    }

    public abstract class BaseContext : DbContext
    {
        protected virtual void Configure(ModelBuilder modelBuilder)
        {
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_InferredApplyConfiguration_ShouldNotTrigger()
    {
        // ApplyConfiguration(config) infers the entity from the argument type even
        // without an explicit generic argument.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var config = new OrderConfiguration();
            modelBuilder.ApplyConfiguration(config);
        }
    }

    public class OrderConfiguration : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.Property(o => o.Price).HasPrecision(18, 4);
        }
    }
" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_OwnedBuilderLocalHelperArgument_ShouldNotTrigger()
    {
        // A local holding an owned-navigation builder carries its owned context
        // into the helper; only Total.Amount is configured.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var total = modelBuilder.Entity<Order>().OwnsOne(o => o.Total);
            ConfigureMoney(total);
        }

        private static void ConfigureMoney(OwnedNavigationBuilder<Order, Money> builder)
        {
            builder.Property(m => m.Amount).HasPrecision(18, 4);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
        public Money Tax { get; set; }
    }

    [Owned]
    public class Money
    {
        public decimal {|LC049:Amount|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_CapturedLocalRetargetedBeforeLocalFunction_ShouldTrigger()
    {
        // The local function sees the write that reaches its call site: p targets
        // Tax when Configure() runs, so Price stays unconfigured.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var p = modelBuilder.Entity<Order>().Property(o => o.Price);
            p = modelBuilder.Entity<Order>().Property(o => o.Tax);
            Configure();

            void Configure()
            {
                p.HasPrecision(18, 4);
            }
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
        public decimal Tax { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_BaseClassConfigLocal_ShouldNotTrigger()
    {
        // A base-class-typed local holding a derived configuration resolves to the
        // concrete implementation.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            BaseConfig config = new DerivedConfig();
            modelBuilder.ApplyConfiguration(config);
        }
    }

    public abstract class BaseConfig : IEntityTypeConfiguration<Order>
    {
        public abstract void Configure(EntityTypeBuilder<Order> builder);
    }

    public class DerivedConfig : BaseConfig
    {
        public override void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.Property(o => o.Price).HasPrecision(18, 4);
        }
    }
" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_FluentAliasPreservesTarget_ShouldNotTrigger()
    {
        // var q = p.IsRequired() returns the same property builder; configuring q
        // configures Price.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var p = modelBuilder.Entity<Order>().Property(o => o.Price);
            var q = p.IsRequired();
            q.HasPrecision(18, 4);
        }
    }
" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_IgnoreAnyDecimalCoversNullable_ShouldNotTrigger()
    {
        // IgnoreAny<decimal>() excludes decimal? from convention mapping too.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            configurationBuilder.IgnoreAny<decimal>();
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal? Discount { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_IgnoreAnyOverriddenByExplicitProperty_ShouldTrigger()
    {
        // An explicit Property() call maps Price despite IgnoreAny<decimal>();
        // the mapped property still needs precision.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            configurationBuilder.IgnoreAny<decimal>();
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(o => o.Price);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_PrivateGetterOwnedNavigation_ShouldNotTrigger()
    {
        // A private-get owned navigation is not discovered by EF convention, so
        // Money is absent from the model.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { private get; set; }
    }

    [Owned]
    public class Money
    {
        public decimal Amount { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_InlineOwnedBuilderHelperArgument_ShouldNotTrigger()
    {
        // ConfigureMoney(b.Entity<Order>().OwnsOne(o => o.Total)) carries the owned
        // context into the helper; only Total.Amount is configured.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            ConfigureMoney(modelBuilder.Entity<Order>().OwnsOne(o => o.Total));
        }

        private static void ConfigureMoney(OwnedNavigationBuilder<Order, Money> builder)
        {
            builder.Property(m => m.Amount).HasPrecision(18, 4);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
        public Money Tax { get; set; }
    }

    [Owned]
    public class Money
    {
        public decimal {|LC049:Amount|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_MetadataSetters_ShouldNotTrigger()
    {
        // Iterating model metadata and calling SetPrecision/SetScale configures
        // decimal properties globally.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                foreach (var property in entityType.GetProperties())
                {
                    property.SetPrecision(18);
                    property.SetScale(4);
                }
            }
        }
    }
" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_ParenthesizedReceiver_ShouldNotTrigger()
    {
        // (b.Entity<Order>()).Property(...) roots at the same builder.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            (modelBuilder.Entity<Order>()).Property(o => o.Price).HasPrecision(18, 4);
        }
    }
" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_MetadataSetterOnProperty_ShouldNotTrigger()
    {
        // Property(o => o.Price).Metadata.SetPrecision(18) scopes to Price only.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(o => o.Price).Metadata.SetPrecision(18);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
        public decimal {|LC049:Tax|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_SelfAssignedFluentBuilder_ShouldNotTrigger()
    {
        // p = p.IsRequired() reassigns the same builder; the RHS resolves the
        // earlier reaching write.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var p = modelBuilder.Entity<Order>().Property(o => o.Price);
            p = p.IsRequired();
            p.HasPrecision(18, 4);
        }
    }
" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_OwnedArgumentFromEntityLocal_ShouldNotTrigger()
    {
        // order.OwnsOne(o => o.Total) targets the owned navigation even though the
        // root local is an entity builder.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var order = modelBuilder.Entity<Order>();
            ConfigureMoney(order.OwnsOne(o => o.Total));
        }

        private static void ConfigureMoney(OwnedNavigationBuilder<Order, Money> builder)
        {
            builder.Property(m => m.Amount).HasPrecision(18, 4);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
        public Money Tax { get; set; }
    }

    [Owned]
    public class Money
    {
        public decimal {|LC049:Amount|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_ReincludedAfterIgnore_ShouldTrigger()
    {
        // Ignore(o => o.Price) then Property(o => o.Price) maps the property again;
        // it still needs precision.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Ignore(o => o.Price);
            modelBuilder.Entity<Order>().Property(o => o.Price);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_IgnoreAfterConfiguration_ShouldNotTrigger()
    {
        // EF evaluates calls in order: the later Ignore() unmaps the property, so no
        // decimal column exists to warn about.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(o => o.Price).HasPrecision(18, 4);
            modelBuilder.Entity<Order>().Ignore(o => o.Price);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_StalePrecisionSurvivesRemapping_ShouldTrigger()
    {
        // HasPrecision -> Ignore -> Property: the Ignore clears the earlier
        // configuration, so the re-mapped property still needs precision.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(o => o.Price).HasPrecision(18, 4);
            modelBuilder.Entity<Order>().Ignore(o => o.Price);
            modelBuilder.Entity<Order>().Property(o => o.Price);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_IgnoreAfterApplyConfiguration_ShouldNotTrigger()
    {
        // ApplyConfiguration runs Configure at the call site; the later Ignore()
        // unmaps the property the configuration set precision on.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfiguration(new OrderConfiguration());
            modelBuilder.Entity<Order>().Ignore(o => o.Price);
        }
    }

    public class OrderConfiguration : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.Property(o => o.Price).HasPrecision(18, 4);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_PropertyAfterApplyConfiguration_ShouldNotTrigger()
    {
        // The later Property() call remaps the property the configuration ignored;
        // the property is mapped again and still needs precision — but here the
        // configuration set precision and the later call does not unmap it.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfiguration(new OrderConfiguration());
            modelBuilder.Entity<Order>().Property(o => o.Price);
        }
    }

    public class OrderConfiguration : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.Property(o => o.Price).HasPrecision(18, 4);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_MetadataPropertyScoped_ShouldNotTrigger()
    {
        // entityType.Property(""Price"").SetPrecision scopes to Price only; other
        // decimals on the entity still warn.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var entityType = modelBuilder.Model.FindEntityType(typeof(Order));
            entityType.Property(""Price"").SetPrecision(18);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
        public decimal {|LC049:Total|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_MetadataLocalScoped_ShouldNotTrigger()
    {
        // var p = builder.Property(o => o.Price); p.Metadata.SetPrecision(18)
        // scopes to Price.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var p = modelBuilder.Entity<Order>().Property(o => o.Price);
            p.Metadata.SetPrecision(18);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_EntityCallAfterIgnore_ShouldTrigger()
    {
        // modelBuilder.Ignore<Order>() excludes the entity; a later Entity<Order>()
        // call re-includes it, so its decimals warn again.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Ignore<Order>();
            modelBuilder.Entity<Order>().Property(o => o.Price);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_CallbackIgnoreThenChainedProperty_ShouldTrigger()
    {
        // EF runs the OwnsOne callback during the call, then the chained Property()
        // remaps Price — the property ends mapped without precision.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>()
                .OwnsOne(o => o.Total, _ => modelBuilder.Entity<Order>().Ignore(o => o.Price))
                .Property(o => o.Price);
        }
    }

    public class Money
    {
        public decimal {|LC049:Amount|} { get; set; }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_MetadataFindPropertyScoped_ShouldNotTrigger()
    {
        // Metadata.FindProperty(""Price"").SetPrecision scopes to Price; unrelated
        // decimals still warn.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Metadata.FindProperty(""Price"").SetPrecision(18);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
        public decimal {|LC049:Total|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_EntityRecreatedAfterIgnore_ShouldTrigger()
    {
        // Ignore<Order>() drops the entity and its fluent configuration; the later
        // Entity<Order>() recreates it without the earlier precision.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(o => o.Price).HasPrecision(18, 4);
            modelBuilder.Ignore<Order>();
            modelBuilder.Entity<Order>();
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_AssemblyConfigIgnoreThenRemap_ShouldTrigger()
    {
        // ApplyConfigurationsFromAssembly runs the configuration's Ignore at the
        // call site; the later Property() remaps Price without precision.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(MyDbContext).Assembly);
            modelBuilder.Entity<Order>().Property(o => o.Price);
        }
    }

    public class OrderConfiguration : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.Ignore(o => o.Price);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_RepeatedApplyConfiguration_ShouldNotTrigger()
    {
        // A second ApplyConfiguration re-executes Configure: the re-applied Ignore
        // wins over the intervening Property() remap.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfiguration(new OrderConfiguration());
            modelBuilder.Entity<Order>().Property(o => o.Price);
            modelBuilder.ApplyConfiguration(new OrderConfiguration());
        }
    }

    public class OrderConfiguration : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.Ignore(o => o.Price);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_MetadataSetterOnUnrelatedBuilder_ShouldTrigger()
    {
        // A metadata setter on a different ModelBuilder configures nothing in this
        // context — Order.Price still warns.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var other = new ModelBuilder();
            other.Entity<Order>().Property(o => o.Price).Metadata.SetPrecision(18);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_MetadataAliasScoped_ShouldNotTrigger()
    {
        // var p = builder.Property(o => o.Price).Metadata; p.SetPrecision(18)
        // scopes to Price; unrelated decimals still warn.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var p = modelBuilder.Entity<Order>().Property(o => o.Price).Metadata;
            p.SetPrecision(18);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
        public decimal {|LC049:Tax|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_RepeatedAssemblyApplication_ShouldNotTrigger()
    {
        // A second unfiltered ApplyConfigurationsFromAssembly re-executes the
        // configuration's Ignore, leaving Price unmapped.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(MyDbContext).Assembly);
            modelBuilder.Entity<Order>().Property(o => o.Price);
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(MyDbContext).Assembly);
        }
    }

    public class OrderConfiguration : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.Ignore(o => o.Price);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_AttributeConfigIgnoreThenFluentRemap_ShouldTrigger()
    {
        // [EntityTypeConfiguration] runs when EF maps the entity — before
        // OnModelCreating — so the later Property() remaps Price without precision.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(o => o.Price);
        }
    }

    public class OrderConfiguration : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.Ignore(o => o.Price);
        }
    }

    [EntityTypeConfiguration(typeof(OrderConfiguration))]
    public class Order
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_NotMappedThenExplicitProperty_ShouldTrigger()
    {
        // Fluent Property() overrides [NotMapped]: the property maps and still
        // needs precision.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(o => o.Price);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        [NotMapped]
        public decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_IgnoreAnyTypeOf_ShouldNotTrigger()
    {
        // configurationBuilder.IgnoreAny(typeof(decimal)) excludes decimal from
        // convention mapping — no implicit column exists.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            configurationBuilder.IgnoreAny(typeof(decimal));
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_PropertyTypeOverload_ShouldNotTrigger()
    {
        // Property(typeof(decimal), "Price") names the property in the second
        // argument; the precision still applies.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(typeof(decimal), ""Price"").HasPrecision(18, 4);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_EntityMetadataIteration_ShouldNotTrigger()
    {
        // Iterating one entity's metadata configures all of its decimals — but
        // only that entity's.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
        public DbSet<Invoice> Invoices { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            foreach (var p in modelBuilder.Entity<Order>().Metadata.GetProperties())
            {
                p.SetPrecision(18);
            }
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }

    public class Invoice
    {
        public int Id { get; set; }
        public decimal {|LC049:Total|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_FilteredMetadataIteration_ShouldNotTrigger()
    {
        // Where(p => p.Name == ""Price"") scopes the configuration to Price;
        // unrelated decimals still warn.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            foreach (var p in modelBuilder.Entity<Order>().Metadata.GetProperties()
                         .Where(p => p.Name == ""Price""))
            {
                p.SetPrecision(18);
            }
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
        public decimal {|LC049:Tax|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_NotMappedEntityThenExplicitEntity_ShouldTrigger()
    {
        // modelBuilder.Entity<Order>() maps the entity even though the class
        // carries [NotMapped] — fluent configuration wins.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>();
        }
    }

    [NotMapped]
    public class Order
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_NullColumnTypeRemovesConfiguration_ShouldTrigger()
    {
        // HasColumnType(null) removes the explicit column type; the property maps
        // to the implicit decimal(18,2) again.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(o => o.Price)
                .HasColumnType(""decimal(18,4)"")
                .HasColumnType(null);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_NullPrecisionKeepsColumnType_ShouldNotTrigger()
    {
        // SetPrecision(null) removes only the precision facet; the column type
        // still maps the property explicitly.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var p = modelBuilder.Entity<Order>().Property(o => o.Price);
            p.Metadata.SetPrecision(18);
            p.Metadata.SetColumnType(""decimal(18,4)"");
            p.Metadata.SetPrecision(null);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_NullPrecisionRemovesConfiguration_ShouldTrigger()
    {
        // SetPrecision(null) after SetPrecision(18) leaves the property on the
        // implicit decimal(18,2) mapping.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var p = modelBuilder.Entity<Order>().Property(o => o.Price);
            p.Metadata.SetPrecision(18);
            p.Metadata.SetPrecision(null);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_SharedPropertyConfiguredOnExplicitDerived_ShouldNotTrigger()
    {
        // The shared base property is configured through a derived entity mapped
        // via Entity<T>() — no DbSet — so the DbSet sibling must not warn.
        var test = Usings + Mocks + @"
        public DbSet<SpecialOrder> SpecialOrders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>();
            modelBuilder.Entity<DerivedOrder>().Property(""Price"").HasPrecision(18, 4);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }

    public class DerivedOrder : Order
    {
    }

    public class SpecialOrder : Order
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_CallbackStatementsRunInOrder_ShouldTrigger()
    {
        // Inside an Entity<T>(e => ...) callback the statements run in source
        // order: the later HasColumnType(null) clears the earlier column type.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>(e =>
            {
                e.Property(o => o.Price).HasColumnType(""decimal(18,4)"");
                e.Property(o => o.Price).HasColumnType(null);
            });
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_AssemblyConfigsApplyInFullNameOrder_ShouldNotTrigger()
    {
        // EF applies discovered configurations in Type.FullName order: AReset
        // runs before ZSet, so the column type survives.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(MyDbContext).Assembly);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }

    public class ZSet : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.Property(o => o.Price).HasColumnType(""decimal(18,4)"");
        }
    }

    public class AReset : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.Property(o => o.Price).HasColumnType(null);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_NullScaleKeepsPrecision_ShouldNotTrigger()
    {
        // HasPrecision(18, 4) sets precision and scale; SetScale(null) removes
        // only the scale facet — explicit precision remains.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var p = modelBuilder.Entity<Order>().Property(o => o.Price);
            p.HasPrecision(18, 4);
            p.Metadata.SetScale(null);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_DeadBranchRemoval_ShouldNotTrigger()
    {
        // if (false) never runs: the clearing call inside it cannot erase the
        // real column-type configuration.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(o => o.Price)
                .HasColumnType(""decimal(18,4)"");
            if (false)
                modelBuilder.Entity<Order>().Property(o => o.Price)
                    .HasColumnType(null);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_FindEntityTypeScopesToNamedEntity_ShouldTrigger()
    {
        // FindEntityType(typeof(Order)).FindProperty(""Price"") configures only
        // Order.Price; Invoice.Price still warns.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
        public DbSet<Invoice> Invoices { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Model.FindEntityType(typeof(Order))
                .FindProperty(""Price"").SetPrecision(18);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }

    public class Invoice
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_StoredCallbackConfiguresOnlyItsEntity_ShouldTrigger()
    {
        // The Action<EntityTypeBuilder<Order>> local configures Order.Price when
        // passed to Entity<Order>(cb); Invoice.Price still warns.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
        public DbSet<Invoice> Invoices { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            Action<EntityTypeBuilder<Order>> configure =
                e => e.Property(o => o.Price).HasPrecision(18, 4);
            modelBuilder.Entity<Order>(configure);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }

    public class Invoice
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_OwnsOneOverridesNotMappedNavigation_ShouldTrigger()
    {
        // OwnsOne(o => o.Total) maps the navigation explicitly even though it
        // carries [NotMapped]; Money.Amount still needs precision.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().OwnsOne(o => o.Total);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        [NotMapped]
        public Money Total { get; set; }
    }

    public class Money
    {
        public decimal {|LC049:Amount|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_OwnsOneAfterIgnore_ShouldTrigger()
    {
        // Ignore(o => o.Total) then OwnsOne(o => o.Total): the explicit call
        // maps the navigation, so Money.Amount warns.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Ignore(o => o.Total);
            modelBuilder.Entity<Order>().OwnsOne(o => o.Total);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
    }

    public class Money
    {
        public decimal {|LC049:Amount|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_FluentRemovalDefeatsPrecisionAttribute_ShouldTrigger()
    {
        // [Precision(18, 4)] is overridden by fluent configuration: removing
        // both facets through metadata leaves the property unconfigured.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var p = modelBuilder.Entity<Order>().Property(o => o.Price);
            p.Metadata.SetPrecision(null);
            p.Metadata.SetScale(null);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        [Precision(18, 4)]
        public decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_StoredCallbackRunsAtCallSite_ShouldNotTrigger()
    {
        // The stored lambda ignores Price, but EF runs it inside Entity<Order>(cb)
        // — after the earlier Property() call, so the ignore wins and no warning.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            Action<EntityTypeBuilder<Order>> ignore = e => e.Ignore(""Price"");
            modelBuilder.Entity<Order>().Property(o => o.Price);
            modelBuilder.Entity<Order>(ignore);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_ColumnAttributePlusPrecisionAttribute_ShouldNotTrigger()
    {
        // HasColumnType(null) removes only the column-type facet; the surviving
        // [Precision] still configures the property.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(o => o.Price).HasColumnType(null);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        [Column(TypeName = ""decimal(18,4)"")]
        [Precision(18, 4)]
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_SingleArgPrecisionRemoved_ShouldTrigger()
    {
        // HasPrecision(18) supplies precision only; SetPrecision(null) removes it.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var p = modelBuilder.Entity<Order>().Property(o => o.Price);
            p.HasPrecision(18);
            p.Metadata.SetPrecision(null);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_SingleArgPrecisionAttributeRemoved_ShouldTrigger()
    {
        // [Precision(18)] supplies precision only; SetPrecision(null) defeats it.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var p = modelBuilder.Entity<Order>().Property(o => o.Price);
            p.Metadata.SetPrecision(null);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        [Precision(18)]
        public decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_NotMappedOwnerExplicitEntityOwnedDecimal_ShouldTrigger()
    {
        // Entity<Order>() maps the [NotMapped] owner; its [Owned] navigation's
        // unconfigured decimal warns.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>();
        }
    }

    [NotMapped]
    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
    }

    [Owned]
    public class Money
    {
        public decimal {|LC049:Amount|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }


    [Fact]
    public async Task TestCrime_MetadataIterationThroughEntityLocal_ShouldTrigger()
    {
        // order.Metadata.GetProperties() scopes to Order; Invoice.Total still warns.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
        public DbSet<Invoice> Invoices { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var order = modelBuilder.Entity<Order>();
            foreach (var p in order.Metadata.GetProperties())
                p.SetPrecision(18);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }

    public class Invoice
    {
        public int Id { get; set; }
        public decimal {|LC049:Total|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_ReassignedCallbackDoesNotConfigure_ShouldTrigger()
    {
        // The lambda reaching Entity<Order>(cb) is the empty reassignment, not
        // the declaration initializer.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            Action<EntityTypeBuilder<Order>> cb =
                e => e.Property(o => o.Price).HasPrecision(18, 4);
            cb = e => { };
            modelBuilder.Entity<Order>(cb);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_OwnedMetadataRemovalDefeatsAttribute_ShouldTrigger()
    {
        // Removals recorded under the owned usage (Order|Total|Amount) defeat
        // the [Precision] on Money.Amount.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().OwnsOne(o => o.Total, b =>
            {
                var p = b.Property(m => m.Amount);
                p.Metadata.SetPrecision(null);
                p.Metadata.SetScale(null);
            });
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
    }

    public class Money
    {
        [Precision(18, 4)]
        public decimal {|LC049:Amount|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_NotMappedOwnedTypeMappedByOwnsOne_ShouldTrigger()
    {
        // OwnsOne maps the [NotMapped] owned class explicitly; its unconfigured
        // decimal warns.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().OwnsOne(o => o.Total);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
    }

    [NotMapped]
    public class Money
    {
        public decimal {|LC049:Amount|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_SetColumnTypeNullRemovesColumnType_ShouldTrigger()
    {
        // SetColumnType(null) clears the only recorded facet, so the property
        // is unconfigured again.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var p = modelBuilder.Entity<Order>().Property(o => o.Price);
            p.Metadata.SetColumnType(""decimal(18,4)"");
            p.Metadata.SetColumnType(null);
        }
    }
" + OrderEntityMarked + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_HasDefaultValueNullKeepsColumnType_ShouldNotTrigger()
    {
        // HasDefaultValue(value: null) is not a removal; the column type stays.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(o => o.Price)
                .HasColumnType(""decimal(18,4)"")
                .HasDefaultValue(null);
        }
    }
" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_WhereFilteredMetadataIterationScopesToProperty_ShouldTrigger()
    {
        // The Where filter scopes the iteration to Tax; Price is untouched.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var entity = modelBuilder.Entity<Order>().Metadata;
            foreach (var p in entity.GetProperties().Where(p => p.Name == ""Tax""))
            {
                p.SetPrecision(18);
                p.SetScale(4);
            }
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
        public decimal Tax { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_GlobalConventionDefeatedByRemoval_ShouldTrigger()
    {
        // Properties<decimal>() configures every decimal, but the explicit
        // removal of both facets on Price wins.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            configurationBuilder.Properties<decimal>().HavePrecision(18, 4);
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var p = modelBuilder.Entity<Order>().Property(o => o.Price);
            p.Metadata.SetPrecision(null);
            p.Metadata.SetScale(null);
        }
    }
" + OrderEntityMarked + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_RemovalPropagatesAcrossHierarchy_ShouldTrigger()
    {
        // Derived shares Base.Price's column; removing its facets on Derived
        // leaves the shared property unconfigured.
        var test = Usings + Mocks + @"
        public DbSet<Derived> Deriveds { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Base>().Property(b => b.Price).HasPrecision(18, 4);
            var p = modelBuilder.Entity<Derived>().Property(d => d.Price);
            p.Metadata.SetPrecision(null);
            p.Metadata.SetScale(null);
        }
    }

    public class Base
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }

    public class Derived : Base
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_EagerArgumentRunsBeforeCallback_ShouldNotTrigger()
    {
        // C# evaluates arguments before the call: RemovePrecision runs first,
        // then the Entity callback reconfigures the property.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>(
                e => e.Property(o => o.Price).HasPrecision(18, 4),
                RemovePrecision(modelBuilder));
        }

        private static object RemovePrecision(ModelBuilder modelBuilder)
        {
            var p = modelBuilder.Entity<Order>().Property(o => o.Price);
            p.Metadata.SetPrecision(null);
            p.Metadata.SetScale(null);
            return null;
        }
    }
" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_IgnoredEntityReappliedByConfiguration_ShouldTrigger()
    {
        // ApplyConfiguration calls Entity<T>() internally: the ignored entity is
        // remapped, and its unconfigured decimal warns.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Ignore<Order>();
            modelBuilder.ApplyConfiguration(new OrderConfiguration());
        }
    }

    public class OrderConfiguration : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
        }
    }
" + OrderEntityMarked + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_FindEntityTypeMetadataIterationScopesToEntity_ShouldTrigger()
    {
        // FindEntityType(typeof(Order)) scopes the iteration to Order; Invoice's
        // decimal stays unconfigured.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
        public DbSet<Invoice> Invoices { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            foreach (var p in modelBuilder.Model.FindEntityType(typeof(Order)).GetProperties())
            {
                p.SetPrecision(18);
                p.SetScale(4);
            }
        }
    }
" + OrderEntity + @"

    public class Invoice
    {
        public int Id { get; set; }
        public decimal {|LC049:Total|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_UnmappedBaseRemovalDoesNotPropagate_ShouldTrigger()
    {
        // Base is not mapped: Derived1 and Derived2 map Price independently.
        // Removing facets on Derived2 leaves Derived1 configured — only
        // Derived2 reports.
        var test = Usings + Mocks + @"
        public DbSet<Derived1> First { get; set; }
        public DbSet<Derived2> Second { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Derived1>().Property(d => d.Price).HasPrecision(18, 4);
            var p = modelBuilder.Entity<Derived2>().Property(d => d.Price);
            p.Metadata.SetPrecision(null);
            p.Metadata.SetScale(null);
        }
    }

    public class Base
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }

    public class Derived1 : Base
    {
    }

    public class Derived2 : Base
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_GlobalColumnTypeConventionDefeatedByRemoval_ShouldTrigger()
    {
        // HaveColumnType supplies only the columntype facet; HasColumnType(null)
        // removes it for Price, so the convention no longer covers it.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            configurationBuilder.Properties<decimal>().HaveColumnType(""decimal(18,4)"");
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(o => o.Price).HasColumnType(null);
        }
    }
" + OrderEntityMarked + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_BulkMetadataRemovalClearsPropertyConfiguration_ShouldTrigger()
    {
        // The entity-wide iteration removes precision and scale from every
        // property, including the one configured earlier via Property().
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(o => o.Price).HasPrecision(18, 4);
            foreach (var p in modelBuilder.Entity<Order>().Metadata.GetProperties())
            {
                p.SetPrecision(null);
                p.SetScale(null);
            }
        }
    }
" + OrderEntityMarked + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_NullForgivingMetadataChain_ShouldNotTrigger()
    {
        // The ! operator is transparent to provenance: FindEntityType(...)!.
        // FindProperty("Price")!.SetPrecision scopes to Order.Price.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Model.FindEntityType(typeof(Order))!.FindProperty(""Price"")!.SetPrecision(18);
            modelBuilder.Model.FindEntityType(typeof(Order))!.FindProperty(""Price"")!.SetScale(4);
        }
    }
" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_ParenthesizedBuilderWrite_ShouldNotTrigger()
    {
        // var order = (modelBuilder.Entity<Order>()); keeps the builder's
        // provenance through the parentheses.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var order = (modelBuilder.Entity<Order>());
            order.Property(o => o.Price).HasPrecision(18, 4);
        }
    }
" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_GetterOnlyNavigationNotMappedBySiblingOwnsOne_ShouldNotTrigger()
    {
        // Total is explicitly owned and configured; Computed is a getter-only
        // reference EF never maps. Only Total's usage counts.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().OwnsOne(o => o.Total, b =>
                b.Property(m => m.Amount).HasPrecision(18, 4));
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
        public Money Computed => Total;
    }

    public class Money
    {
        public decimal Amount { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_IgnoreNavigationClearsOwnedConfiguration_ShouldTrigger()
    {
        // Ignore(Total) discards the owned mapping and its configuration; the
        // second OwnsOne recreates it without precision.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().OwnsOne(o => o.Total, b =>
                b.Property(m => m.Amount).HasPrecision(18, 4));
            modelBuilder.Entity<Order>().Ignore(o => o.Total);
            modelBuilder.Entity<Order>().OwnsOne(o => o.Total);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
    }

    public class Money
    {
        public decimal {|LC049:Amount|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_PerUsageFacetRemovalKeepsAttribute_ShouldNotTrigger()
    {
        // Each owned usage is a distinct column: Total loses precision, SubTotal
        // loses scale — neither usage removed every facet the attribute
        // supplies, so [Precision] still covers both.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().OwnsOne(o => o.Total, b =>
                b.Property(m => m.Amount).Metadata.SetPrecision(null));
            modelBuilder.Entity<Order>().OwnsOne(o => o.SubTotal, b =>
                b.Property(m => m.Amount).Metadata.SetScale(null));
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
        public Money SubTotal { get; set; }
    }

    public class Money
    {
        [Precision(18, 4)]
        public decimal Amount { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_InterfaceTypedFieldConfiguration_ShouldNotTrigger()
    {
        // The field's initializer names the concrete configuration; EF applies
        // it, so the property is configured.
        var test = Usings + Mocks + @"
        private readonly IEntityTypeConfiguration<Order> _config = new OrderConfiguration();

        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfiguration(_config);
        }
    }

    public class OrderConfiguration : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.Property(o => o.Price).HasPrecision(18, 4);
        }
    }
" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_NamedArgumentOwnsOneCallback_ShouldNotTrigger()
    {
        // Named arguments reorder the parameter list: the callback overload
        // still returns the owner's builder, so .Property(o => o.Price)
        // configures Order.Price.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>()
                .OwnsOne(buildAction: b => b.Property(m => m.Amount).HasPrecision(18, 4),
                    navigation: o => o.Total)
                .Property(o => o.Price).HasPrecision(18, 4);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
        public Money Total { get; set; }
    }

    public class Money
    {
        public decimal Amount { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_ParenthesizedLocalWrite_ShouldNotTrigger()
    {
        // var p = (modelBuilder.Entity<Order>().Property(o => o.Price)); keeps
        // the property target through the parentheses.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var p = (modelBuilder.Entity<Order>().Property(o => o.Price));
            p.HasPrecision(18, 4);
        }
    }
" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_ParameterAliasKeepsEntityContext_ShouldTrigger()
    {
        // var target = order resolves through the bound parameter: Order.Price
        // is configured, Invoice.Price is not.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
        public DbSet<Invoice> Invoices { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            Configure(modelBuilder.Entity<Order>(), modelBuilder.Entity<Invoice>());
        }

        private static void Configure(EntityTypeBuilder<Order> order, EntityTypeBuilder<Invoice> invoice)
        {
            var target = order;
            target.Property(o => o.Price).HasPrecision(18, 4);
        }
    }
" + OrderEntity + @"

    public class Invoice
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_GenericHelperTypeSubstitution_ShouldTrigger()
    {
        // Configure<Order>(modelBuilder) substitutes T = Order inside the
        // helper: Entity<T>().Property(""Price"") configures Order.Price only.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
        public DbSet<Invoice> Invoices { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            Configure<Order>(modelBuilder);
        }

        private static void Configure<T>(ModelBuilder b) where T : class
        {
            b.Entity<T>().Property(""Price"").HasPrecision(18, 4);
        }
    }
" + OrderEntity + @"

    public class Invoice
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_ReassignedHelperParameterLosesRooting_ShouldTrigger()
    {
        // b = new ModelBuilder().Entity<Order>() retargets the parameter to an
        // unrelated model; the later configuration does not apply.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            Configure(modelBuilder.Entity<Order>());
        }

        private static void Configure(EntityTypeBuilder<Order> b)
        {
            b = new ModelBuilder().Entity<Order>();
            b.Property(o => o.Price).HasPrecision(18, 4);
        }
    }
" + OrderEntityMarked + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_FilteredIterationFacetsRemoved_ShouldTrigger()
    {
        // The Where-filtered iteration records real facets; removing both
        // leaves Price unconfigured.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            foreach (var p in modelBuilder.Entity<Order>().Metadata.GetProperties().Where(p => p.Name == ""Price""))
            {
                p.SetPrecision(18);
                p.SetScale(4);
            }

            var prop = modelBuilder.Entity<Order>().Property(o => o.Price);
            prop.Metadata.SetPrecision(null);
            prop.Metadata.SetScale(null);
        }
    }
" + OrderEntityMarked + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_EntityWideIterationDefeatedByRemoval_ShouldTrigger()
    {
        // The entity-wide loop supplies precision and scale; removing both on
        // Price defeats the entity-wide configuration for that property.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            foreach (var p in modelBuilder.Entity<Order>().Metadata.GetProperties())
            {
                p.SetPrecision(18);
                p.SetScale(4);
            }

            var prop = modelBuilder.Entity<Order>().Property(o => o.Price);
            prop.Metadata.SetPrecision(null);
            prop.Metadata.SetScale(null);
        }
    }
" + OrderEntityMarked + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_BulkRemovalDefeatsAttribute_ShouldTrigger()
    {
        // The entity-wide removal loop records removals even for properties
        // never fluently configured, defeating [Precision].
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            foreach (var p in modelBuilder.Entity<Order>().Metadata.GetProperties())
            {
                p.SetPrecision(null);
                p.SetScale(null);
            }
        }
    }

    public class Order
    {
        public int Id { get; set; }
        [Precision(18, 4)]
        public decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_ModelWideFilteredIterationScopesToName_ShouldTrigger()
    {
        // The Where filter scopes the model-wide iteration to "Tax"; Price is
        // untouched.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            foreach (var e in modelBuilder.Model.GetEntityTypes())
            {
                foreach (var p in e.GetProperties().Where(p => p.Name == ""Tax""))
                {
                    p.SetPrecision(18);
                    p.SetScale(4);
                }
            }
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
        public decimal Tax { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_StoredCallbackNestedOwnsOneParameter_ShouldNotTrigger()
    {
        // The stored lambda's parameter binds to Order; the nested OwnsOne
        // callback parameter resolves to the owned navigation, not Order.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            System.Action<EntityTypeBuilder<Order>> configure = e =>
                e.OwnsOne(o => o.Total, b => b.Property(m => m.Amount).HasPrecision(18, 4));
            modelBuilder.Entity<Order>(configure);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
    }

    public class Money
    {
        public decimal Amount { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_BulkRemovalDefeatsInheritedAttribute_ShouldTrigger()
    {
        // The entity-wide removal loop covers inherited properties too.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            foreach (var p in modelBuilder.Entity<Order>().Metadata.GetProperties())
            {
                p.SetPrecision(null);
                p.SetScale(null);
            }
        }
    }

    public class Base
    {
        [Precision(18, 4)]
        public decimal {|LC049:Price|} { get; set; }
    }

    public class Order : Base
    {
        public int Id { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_NonGenericCollectionOwnsMany_ShouldTrigger()
    {
        // MoneyCollection : List<Money> implements IEnumerable<Money>; the
        // owned element type resolves through the interface.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().OwnsMany<Money>(o => o.Lines);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public MoneyCollection Lines { get; set; }
    }

    public class MoneyCollection : System.Collections.Generic.List<Money>
    {
    }

    public class Money
    {
        public decimal {|LC049:Amount|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_PartialClassFieldConfiguration_ShouldNotTrigger()
    {
        // The field initializer lives in another syntax tree; its own semantic
        // model resolves the concrete configuration type.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfiguration(_config);
        }
    }
" + OrderEntity + @"
}";

        var partial = @"
namespace TestNamespace
{
    public partial class MyDbContext
    {
        private readonly Microsoft.EntityFrameworkCore.IEntityTypeConfiguration<Order> _config = new OrderConfiguration();
    }

    public class OrderConfiguration : Microsoft.EntityFrameworkCore.IEntityTypeConfiguration<Order>
    {
        public void Configure(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<Order> builder)
        {
            builder.Property(o => o.Price).HasPrecision(18, 4);
        }
    }
}";

        var testObj = new Microsoft.CodeAnalysis.CSharp.Testing.CSharpAnalyzerTest<
            LinqContraband.Analyzers.LC049_DecimalMissingPrecision.DecimalMissingPrecisionAnalyzer,
            Microsoft.CodeAnalysis.Testing.Verifiers.XUnitVerifier>();
        testObj.TestState.Sources.Add(test);
        testObj.TestState.Sources.Add(partial);
        await testObj.RunAsync();
    }

    [Fact]
    public async Task TestCrime_FindPropertyLocalScopesToProperty_ShouldTrigger()
    {
        // var p = ...Metadata.FindProperty(""Price"") tracks a property-scoped
        // local; Tax stays unconfigured.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var p = modelBuilder.Entity<Order>().Metadata.FindProperty(""Price"");
            p.SetPrecision(18);
            p.SetScale(4);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
        public decimal {|LC049:Tax|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_OverrideRemovalClearsSharedProperty_ShouldTrigger()
    {
        // Derived.Price overrides Base.Price — one shared column. Removing
        // facets through Derived clears the Base configuration.
        var test = Usings + Mocks + @"
        public DbSet<Base> Bases { get; set; }
        public DbSet<Derived> Deriveds { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Base>().Property(b => b.Price).HasPrecision(18, 4);
            var p = modelBuilder.Entity<Derived>().Property(d => d.Price);
            p.Metadata.SetPrecision(null);
            p.Metadata.SetScale(null);
        }
    }

    public class Base
    {
        public int Id { get; set; }
        public virtual decimal {|LC049:Price|} { get; set; }
    }

    public class Derived : Base
    {
        public override decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_UnmappedBaseBulkRemovalDoesNotDefeatSibling_ShouldTrigger()
    {
        // Base is unmapped: A's removal loop records no Base key, so B's
        // attribute survives — only A reports.
        var test = Usings + Mocks + @"
        public DbSet<A> As { get; set; }
        public DbSet<B> Bs { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            foreach (var p in modelBuilder.Entity<A>().Metadata.GetProperties())
            {
                p.SetPrecision(null);
                p.SetScale(null);
            }
        }
    }

    public abstract class Base
    {
        public int Id { get; set; }
        [Precision(18, 4)]
        public decimal {|LC049:Price|} { get; set; }
    }

    public class A : Base
    {
    }

    public class B : Base
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_BulkReconfigurationClearsRemovals_ShouldNotTrigger()
    {
        // The entity-wide loop restores precision and scale after the
        // per-property removal; the stale removal markers are cleared.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var q = modelBuilder.Entity<Order>().Property(o => o.Price);
            q.Metadata.SetPrecision(null);
            q.Metadata.SetScale(null);
            foreach (var p in modelBuilder.Entity<Order>().Metadata.GetProperties())
            {
                p.SetPrecision(18);
                p.SetScale(4);
            }
        }
    }
" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_NestedEntityClrName_ShouldNotTrigger()
    {
        // EF names nested types Outer+Order; the string overload resolves it.
        var test = Usings + Mocks + @"
        public DbSet<Outer.Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity(""TestNamespace.Outer+Order"").Property(""Price"").HasPrecision(18, 4);
        }
    }

    public class Outer
    {
        public class Order
        {
            public int Id { get; set; }
            public decimal Price { get; set; }
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_DerivedPrecisionAttribute_ShouldNotTrigger()
    {
        // MoneyPrecisionAttribute : PrecisionAttribute applies precision; EF
        // reads the base attribute.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
    }

    public class MoneyPrecisionAttribute : PrecisionAttribute
    {
        public MoneyPrecisionAttribute() : base(18, 4) {}
    }

    public class Order
    {
        public int Id { get; set; }
        [MoneyPrecision]
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_InheritedNotMappedEntity_ShouldNotTrigger()
    {
        // [NotMapped] is inherited: Order derives from a [NotMapped] base and
        // is excluded unless explicitly remapped.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
    }

    [NotMapped]
    public class Base
    {
        public int Id { get; set; }
    }

    public class Order : Base
    {
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_DirectlyInvokedDelegate_ShouldNotTrigger()
    {
        // configure(b.Entity<Order>()) invokes the stored lambda at the call
        // site with the argument bound.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            System.Action<EntityTypeBuilder<Order>> configure =
                e => e.Property(o => o.Price).HasPrecision(18, 4);
            configure(modelBuilder.Entity<Order>());
        }
    }
" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_DetachedEntityDoesNotShareBaseConfiguration_ShouldTrigger()
    {
        // HasBaseType(null) detaches Derived from Base: Base.Price's
        // configuration does not cover Derived.Price.
        var test = Usings + Mocks + @"
        public DbSet<Base> Bases { get; set; }
        public DbSet<Derived> Deriveds { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Base>().Property(b => b.Price).HasPrecision(18, 4);
            modelBuilder.Entity<Derived>().HasBaseType(null);
        }
    }

    public class Base
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }

    public class Derived : Base
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_OwnedUsageRemovalDefeatsTypeConfiguration_ShouldTrigger()
    {
        // The [EntityTypeConfiguration] configures Money.Amount, but the
        // OwnsOne callback removes both facets for the Order.Total usage.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().OwnsOne(o => o.Total, b =>
            {
                var p = b.Property(m => m.Amount);
                p.Metadata.SetPrecision(null);
                p.Metadata.SetScale(null);
            });
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
    }

    [EntityTypeConfiguration(typeof(MoneyConfiguration))]
    public class Money
    {
        public decimal {|LC049:Amount|} { get; set; }
    }

    public class MoneyConfiguration : IEntityTypeConfiguration<Money>
    {
        public void Configure(EntityTypeBuilder<Money> builder)
        {
            builder.Property(m => m.Amount).HasPrecision(18, 4);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_EagerArgumentInsideCallback_ShouldNotTrigger()
    {
        // ResetFacets(e) evaluates before HasPrecision runs: the removal is
        // overwritten by the new precision.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>(e =>
                e.Property(o => o.Price).HasPrecision(18, ResetFacets(e)));
        }

        private static int ResetFacets(EntityTypeBuilder<Order> e)
        {
            var p = e.Property(o => o.Price);
            p.Metadata.SetPrecision(null);
            p.Metadata.SetScale(null);
            return 4;
        }
    }
" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_DerivedColumnAttribute_ShouldNotTrigger()
    {
        // MoneyColumnAttribute : ColumnAttribute carries the inherited TypeName.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
    }

    public class MoneyColumnAttribute : ColumnAttribute
    {
    }

    public class Order
    {
        public int Id { get; set; }
        [MoneyColumn(TypeName = ""decimal(18,4)"")]
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_DetachedCandidateDoesNotShareConfiguration_ShouldTrigger()
    {
        // Derived is detached from Base: configuring Derived.Price does not
        // cover Base.Price's column.
        var test = Usings + Mocks + @"
        public DbSet<Base> Bases { get; set; }
        public DbSet<Derived> Deriveds { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Derived>().HasBaseType(null);
            modelBuilder.Entity<Derived>().Property(d => d.Price).HasPrecision(18, 4);
        }
    }

    public class Base
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }

    public class Derived : Base
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_UnrootedDelegateArgument_ShouldTrigger()
    {
        // configure(new ModelBuilder()) binds the lambda's parameter to an
        // unrelated model; the configuration does not apply.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            System.Action<EntityTypeBuilder<Order>> configure =
                e => e.Property(o => o.Price).HasPrecision(18, 4);
            configure(new ModelBuilder().Entity<Order>());
        }
    }
" + OrderEntityMarked + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }
    [Fact]
    public async Task TestCrime_DetachedViaLocalDoesNotShareBaseConfiguration_ShouldTrigger()
    {
        // var d = modelBuilder.Entity<Derived>(); d.HasBaseType(null) detaches
        // through the local; Base.Price's configuration does not cover Derived.
        var test = Usings + Mocks + @"
        public DbSet<Base> Bases { get; set; }
        public DbSet<Derived> Deriveds { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Base>().Property(b => b.Price).HasPrecision(18, 4);
            var d = modelBuilder.Entity<Derived>();
            d.HasBaseType(null);
        }
    }

    public class Base
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }

    public class Derived : Base
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_MethodGroupCallbackOverride_ShouldNotTrigger()
    {
        // The concrete context's override of the virtual callback runs; the
        // base implementation is empty.
        var test = Usings + Mocks + @"
    }

    public abstract class BaseContext : DbContext
    {
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>(ConfigureOrder);
        }

        protected virtual void ConfigureOrder(EntityTypeBuilder<Order> e)
        {
        }
    }

    public class DerivedContext : BaseContext
    {
        protected override void ConfigureOrder(EntityTypeBuilder<Order> e)
        {
            e.Property(o => o.Price).HasPrecision(18, 4);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_DerivedColumnAttributeConstructorTypeName_ShouldNotTrigger()
    {
        // The derived attribute's constructor assigns the inherited TypeName.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
    }

    public class MoneyColumnAttribute : ColumnAttribute
    {
        public MoneyColumnAttribute()
        {
            TypeName = ""decimal(18,4)"";
        }
    }

    public class Order
    {
        public int Id { get; set; }
        [MoneyColumn]
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_StaticDbSetNotDiscovered_ShouldNotTrigger()
    {
        // EF excludes static DbSet properties from entity discovery.
        var test = Usings + Mocks + @"
        public static DbSet<Order> Orders { get; set; }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_PrivateGetterCollectionNotMapped_ShouldNotTrigger()
    {
        // A private-get collection navigation is not discovered by convention.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
    }

    public class Order
    {
        public int Id { get; set; }
        public System.Collections.Generic.List<Money> Totals { private get; set; }
    }

    [Owned]
    public class Money
    {
        public decimal Amount { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    public async Task TestInnocent_NestedFluentOwnsOneChain_ShouldTrigger()
    {
        // OwnsOne(o => o.A).OwnsOne(a => a.B) targets the intermediate owned
        // type; the unresolvable owner stays ambiguous rather than mis-keying
        // the configuration as Order|B|Price.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().OwnsOne(o => o.A).OwnsOne(a => a.B)
                .Property(b => b.Price).HasPrecision(18, 4);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public A A { get; set; }
    }

    public class A
    {
        public B B { get; set; }
    }

    [Owned]
    public class B
    {
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_BulkBaseConfigurationCoversDerived_ShouldNotTrigger()
    {
        // Entity<Base>().Metadata.GetProperties() configures the shared column
        // Derived.Price maps to.
        var test = Usings + Mocks + @"
        public DbSet<Base> Bases { get; set; }
        public DbSet<Derived> Deriveds { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            foreach (var p in modelBuilder.Entity<Base>().Metadata.GetProperties())
            {
                p.SetPrecision(18);
                p.SetScale(4);
            }
        }
    }

    public class Base
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }

    public class Derived : Base
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_DetachedSourceRemovalStaysLocal_ShouldTrigger()
    {
        // Derived is detached: removing its facets does not erase Base.Price's
        // configuration — only Derived reports.
        var test = Usings + Mocks + @"
        public DbSet<Base> Bases { get; set; }
        public DbSet<Derived> Deriveds { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Base>().Property(b => b.Price).HasPrecision(18, 4);
            modelBuilder.Entity<Derived>().HasBaseType(null);
            var p = modelBuilder.Entity<Derived>().Property(d => d.Price);
            p.Metadata.SetPrecision(null);
            p.Metadata.SetScale(null);
        }
    }

    public class Base
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }

    public class Derived : Base
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_CapturedLocalFunctionWrite_ShouldTrigger()
    {
        // SelectTax() reassigns the captured local at its call site: the later
        // HasPrecision lands on Tax, not Price.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var p = modelBuilder.Entity<Order>().Property(o => o.Price);
            SelectTax();
            p.HasPrecision(18, 4);

            void SelectTax()
            {
                p = modelBuilder.Entity<Order>().Property(o => o.Tax);
            }
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
        public decimal Tax { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_RemappedEntityReappliesAttributeConfiguration_ShouldNotTrigger()
    {
        // Ignore<Order>() then Entity<Order>() recreates the entity; EF re-runs
        // its [EntityTypeConfiguration].
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Ignore<Order>();
            modelBuilder.Entity<Order>();
        }
    }

    [EntityTypeConfiguration(typeof(OrderConfiguration))]
    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }

    public class OrderConfiguration : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.Property(o => o.Price).HasPrecision(18, 4);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_DetachedIntermediateStopsSharing_ShouldTrigger()
    {
        // Middle is detached: Base.Price's configuration does not reach
        // Derived through it.
        var test = Usings + Mocks + @"
        public DbSet<Base> Bases { get; set; }
        public DbSet<Derived> Deriveds { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Middle>().HasBaseType(null);
            modelBuilder.Entity<Base>().Property(b => b.Price).HasPrecision(18, 4);
        }
    }

    public class Base
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }

    public class Middle : Base
    {
    }

    public class Derived : Middle
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_ReattachedEntitySharesBaseConfiguration_ShouldNotTrigger()
    {
        // HasBaseType<Base>() after HasBaseType(null) restores the shared
        // mapping; Base.Price's configuration covers Derived.
        var test = Usings + Mocks + @"
        public DbSet<Base> Bases { get; set; }
        public DbSet<Derived> Deriveds { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Derived>().HasBaseType(null);
            modelBuilder.Entity<Derived>().HasBaseType(typeof(Base));
            modelBuilder.Entity<Base>().Property(b => b.Price).HasPrecision(18, 4);
        }
    }

    public class Base
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }

    public class Derived : Base
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_FilteredSequenceAliasKeepsFilter_ShouldTrigger()
    {
        // var properties = ...GetProperties().Where(p => p.Name == "Price") keeps
        // the filter through the local; Tax stays unconfigured.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var properties = modelBuilder.Entity<Order>().Metadata.GetProperties()
                .Where(p => p.Name == ""Price"");
            foreach (var p in properties)
            {
                p.SetPrecision(18);
                p.SetScale(4);
            }
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
        public decimal {|LC049:Tax|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_UnknownFilterDoesNotRemoveGlobally_ShouldNotTrigger()
    {
        // The Where predicate selects a subset we cannot parse; removing facets
        // inside it must not erase Price's configuration.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(o => o.Price).HasPrecision(18, 4);
            foreach (var p in modelBuilder.Entity<Order>().Metadata.GetProperties()
                         .Where(p => p.Name == ""Tax"" || p.Name == ""Fee""))
            {
                p.SetPrecision(null);
                p.SetScale(null);
            }
        }
    }
" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_GenericConventionHelper_ShouldNotTrigger()
    {
        // ConfigurePrecision<decimal>(configurationBuilder) substitutes
        // T = decimal inside the helper: Properties<T>() configures decimals.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            ConfigurePrecision<decimal>(configurationBuilder);
        }

        private static void ConfigurePrecision<T>(ModelConfigurationBuilder builder)
        {
            builder.Properties<T>().HavePrecision(18, 4);
        }
    }
" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_EntityCallDoesNotRerunAttributeConfiguration_ShouldTrigger()
    {
        // [EntityTypeConfiguration] runs once when the entity is first mapped;
        // a later Entity<Order>() call does not re-apply it, so the removal wins.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>();
            modelBuilder.Entity<Order>().Property(o => o.Price).HasColumnType(null);
        }
    }

    public class OrderConfiguration : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.Property(o => o.Price).HasColumnType(""decimal(18,4)"");
        }
    }

    [EntityTypeConfiguration(typeof(OrderConfiguration))]
    public class Order
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_NullConversionRemovesConfiguration_ShouldTrigger()
    {
        // HasConversion((Type)null) clears the conversion facet; the property
        // falls back to the implicit decimal(18,2) mapping.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(o => o.Price).HasConversion<double>();
            modelBuilder.Entity<Order>().Property(o => o.Price).HasConversion((Type)null);
        }
    }
" + OrderEntityMarked + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_BareStaticHasColumnType_ShouldNotTrigger()
    {
        // using static RelationalPropertyBuilderExtensions: a bare static call
        // carries the property builder in its first argument.
        var test = Usings + @"
using static Microsoft.EntityFrameworkCore.RelationalPropertyBuilderExtensions;
" + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            HasColumnType(modelBuilder.Entity<Order>().Property(o => o.Price), ""decimal(18,4)"");
        }
    }
" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_ReassignedConfigurationField_ShouldTrigger()
    {
        // The field initializer names OrderConfiguration, but the reassignment
        // before ApplyConfiguration is the reaching write.
        var test = Usings + Mocks + @"
        private IEntityTypeConfiguration<Order> _config = new OrderConfiguration();

        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            _config = new OtherConfiguration();
            modelBuilder.ApplyConfiguration(_config);
        }
    }

    public class OrderConfiguration : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.Property(o => o.Price).HasPrecision(18, 4);
        }
    }

    public class OtherConfiguration : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.Property(o => o.Price).IsRequired();
        }
    }
" + OrderEntityMarked + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_SelfAssigningLocalFunction_ShouldTrigger()
    {
        // p = p.IsRequired() inside a local function executes at the call site;
        // the RHS resolves the pre-call write (no precision), so Price warns.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var p = modelBuilder.Entity<Order>().Property(o => o.Price);
            SelectTax();

            void SelectTax()
            {
                p = p.IsRequired();
            }
        }
    }
" + OrderEntityMarked + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_HoistedSelfAssignmentThenConfigure_ShouldNotTrigger()
    {
        // The local function's write executes at its call site; the later
        // HasPrecision call resolves p through the hoisted write without
        // recursing into itself.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var p = modelBuilder.Entity<Order>().Property(o => o.Price);
            Configure();
            p.HasPrecision(18, 4);

            void Configure()
            {
                p = p.IsRequired();
            }
        }
    }
" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_HasBaseTypeNullOnConfigureParameter_ShouldTrigger()
    {
        // builder.HasBaseType(null) inside IEntityTypeConfiguration<Derived>
        // detaches Derived: Base's precision no longer covers Derived's column.
        var test = Usings + Mocks + @"
        public DbSet<Base> Bases { get; set; }
        public DbSet<Derived> Deriveds { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfiguration(new DerivedConfiguration());
            modelBuilder.Entity<Base>().Property(b => b.Price).HasPrecision(18, 4);
        }
    }

    public class DerivedConfiguration : IEntityTypeConfiguration<Derived>
    {
        public void Configure(EntityTypeBuilder<Derived> builder)
        {
            builder.HasBaseType(null);
        }
    }

    public class Base
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }

    public class Derived : Base
    {
        public new decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_ReassignedHelperParameterRetargets_ShouldTrigger()
    {
        // order = invoice retargets the parameter: the precision lands on
        // Invoice.Price, leaving Order.Price unconfigured.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
        public DbSet<Invoice> Invoices { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            Configure(modelBuilder.Entity<Order>(), modelBuilder.Entity<Invoice>());
        }

        private static void Configure(EntityTypeBuilder order, EntityTypeBuilder invoice)
        {
            order = invoice;
            order.Property(""Price"").HasPrecision(18, 4);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }

    public class Invoice
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_GenericIgnoreInHelper_ShouldNotTrigger()
    {
        // IgnoreEntity<Order>(modelBuilder) substitutes T = Order inside the
        // helper: builder.Ignore<T>() removes Order from the model.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            IgnoreEntity<Order>(modelBuilder);
        }

        private static void IgnoreEntity<T>(ModelBuilder builder) where T : class
        {
            builder.Ignore<T>();
        }
    }
" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_NamedArgumentAssemblyPredicate_ShouldNotTrigger()
    {
        // Named arguments bind by parameter: the predicate includes only
        // OrderConfiguration, which sets precision.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfigurationsFromAssembly(
                predicate: t => t == typeof(OrderConfiguration),
                assembly: typeof(MyDbContext).Assembly);
        }
    }

    public class OrderConfiguration : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.Property(o => o.Price).HasPrecision(18, 4);
        }
    }

    public class EmptyConfiguration : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
        }
    }
" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_RemovalStopsAtDetachedIntermediate_ShouldTrigger()
    {
        // Middle.HasBaseType(null) breaks sharing between Derived and Base:
        // Derived's removal must not clear Base's recorded precision.
        var test = Usings + Mocks + @"
        public DbSet<Base> Bases { get; set; }
        public DbSet<Derived> Deriveds { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Middle>().HasBaseType(null);
            modelBuilder.Entity<Base>().Property(b => b.Price).HasPrecision(18, 4);
            var p = modelBuilder.Entity<Derived>().Property(d => d.Price).Metadata;
            p.SetPrecision(null);
            p.SetScale(null);
        }
    }

    public class Base
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }

    public class Middle : Base
    {
    }

    public class Derived : Middle
    {
        public new decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_ForeignHasBaseType_ShouldNotTrigger()
    {
        // HasBaseType(null) on another ModelBuilder detaches nothing in this
        // context: Derived still shares Base's configured column.
        var test = Usings + Mocks + @"
        public DbSet<Base> Bases { get; set; }
        public DbSet<Derived> Deriveds { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            new ModelBuilder().Entity<Derived>().HasBaseType(null);
            modelBuilder.Entity<Base>().Property(b => b.Price).HasPrecision(18, 4);
        }
    }

    public class Base
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }

    public class Derived : Base
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }
    [Fact]
    public async Task TestInnocent_IgnoreAnyNullableDecimal_ShouldNotTrigger()
    {
        // IgnoreAny<decimal?>() excludes only nullable decimals from convention
        // mapping; a non-nullable Price still warns.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            configurationBuilder.IgnoreAny<decimal?>();
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal? Price { get; set; }
        public decimal {|LC049:Tax|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_IgnoreNameofShortName_StillMapped()
    {
        // Ignore(nameof(Order)) passes "Order", but EF matches the string
        // overload against the entity's full name ("Domain.Order"): the entity
        // stays mapped and its unconfigured decimal still warns.
        var test = Usings + Mocks + @"
        public DbSet<Domain.Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Ignore(nameof(Domain.Order));
        }
    }

    namespace Domain
    {
        public class Order
        {
            public int Id { get; set; }
            public decimal {|LC049:Price|} { get; set; }
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_HasBaseTypeMapsSharedBase_ShouldNotTrigger()
    {
        // HasBaseType(typeof(BaseOrder)) adds the base to the model: precision
        // set through one derived entity covers the sibling's shared column.
        var test = Usings + Mocks + @"
        public DbSet<Derived1> First { get; set; }
        public DbSet<Derived2> Second { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Derived1>().HasBaseType(typeof(BaseOrder));
            modelBuilder.Entity<Derived2>().HasBaseType(typeof(BaseOrder));
            modelBuilder.Entity<Derived1>().Property(d => d.Price).HasPrecision(18, 4);
        }
    }

    public class BaseOrder
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }

    public class Derived1 : BaseOrder
    {
    }

    public class Derived2 : BaseOrder
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_OwnedRegistrationMapsDecimals_ShouldTrigger()
    {
        // modelBuilder.Owned<Money>() registers the owned type; Order.Total's
        // Amount column maps without precision.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Owned<Money>();
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
    }

    public class Money
    {
        public decimal {|LC049:Amount|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }
    [Fact]
    public async Task TestCrime_ForwardedHelperParameters_ShouldTrigger()
    {
        // Configure forwards both bound builders to Inner; only Invoice.Price
        // is configured, so Order.Price warns.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
        public DbSet<Invoice> Invoices { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            Configure(modelBuilder.Entity<Order>(), modelBuilder.Entity<Invoice>());
        }

        private static void Configure(EntityTypeBuilder order, EntityTypeBuilder invoice)
        {
            Inner(order, invoice);
        }

        private static void Inner(EntityTypeBuilder order, EntityTypeBuilder invoice)
        {
            invoice.Property(""Price"").HasPrecision(18, 4);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }

    public class Invoice
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_PerUsageAttributeCoverage_ShouldNotTrigger()
    {
        // [Precision] on Money.Amount covers usage Total; usage Subtotal removes
        // the facets but configures HasColumnType — both usages are covered.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().OwnsOne(o => o.Total);
            modelBuilder.Entity<Order>().OwnsOne(o => o.Subtotal, b =>
            {
                var p = b.Property(m => m.Amount).Metadata;
                p.SetPrecision(null);
                p.SetScale(null);
                b.Property(m => m.Amount).HasColumnType(""money"");
            });
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
        public Money Subtotal { get; set; }
    }

    public class Money
    {
        [Precision(18, 4)]
        public decimal Amount { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_DetachedDerivedDoesNotInheritBulkConfiguration_ShouldTrigger()
    {
        // Iterating Base's metadata configures Base.Price; Derived is detached,
        // so its independently mapped Price still warns.
        var test = Usings + Mocks + @"
        public DbSet<Base> Bases { get; set; }
        public DbSet<Derived> Deriveds { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Derived>().HasBaseType(null);
            foreach (var p in modelBuilder.Entity<Base>().Metadata.GetProperties())
            {
                p.SetPrecision(18);
                p.SetScale(4);
            }
        }
    }

    public class Base
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }

    public class Derived : Base
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }
    [Fact]
    public async Task TestCrime_NonPrecisionExtensionDoesNotSuppress_ShouldTrigger()
    {
        // HasColumnName is a known EF extension that configures the column name,
        // not precision — it must not suppress LC049.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(o => o.Price).HasColumnName(""Price"");
        }
    }
" + OrderEntityMarked + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_NotMappedOwnedUsageExcluded_ShouldNotTrigger()
    {
        // [NotMapped] on Money.Amount maps no column for Tax; the explicitly
        // configured Total.Amount usage is the only mapped one.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().OwnsOne(o => o.Total, b =>
                b.Property(m => m.Amount).HasPrecision(18, 4));
            modelBuilder.Entity<Order>().OwnsOne(o => o.Tax);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
        public Money Tax { get; set; }
    }

    public class Money
    {
        [NotMapped]
        public decimal Amount { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_NotMappedEntitySkipsAttributeConfiguration_ShouldNotTrigger()
    {
        // [NotMapped] on the entity keeps it out of the model; its
        // [EntityTypeConfiguration] never runs.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
        }
    }

    public class OrderConfiguration : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
        }
    }

    [NotMapped]
    [EntityTypeConfiguration(typeof(OrderConfiguration))]
    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_ConstantEntityNameBindsOtherEntity_ShouldTrigger()
    {
        // Entity(name) with a constant naming Invoice configures Invoice.Price;
        // Order.Price still warns.
        var test = Usings + Mocks + @"
        private const string InvoiceName = ""TestNamespace.Invoice"";

        public DbSet<Order> Orders { get; set; }
        public DbSet<Invoice> Invoices { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity(InvoiceName).Property(""Price"").HasPrecision(18, 4);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }

    public class Invoice
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_AnonymousMethodCallbackKeepsEntityScope_ShouldTrigger()
    {
        // delegate (EntityTypeBuilder<Invoice> e) { ... } configures Invoice;
        // Order.Price still warns.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
        public DbSet<Invoice> Invoices { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Invoice>(delegate (EntityTypeBuilder<Invoice> e)
            {
                e.Property(x => x.Price).HasPrecision(18, 4);
            });
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }

    public class Invoice
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_ModelWideRemovalClearsFacets_ShouldTrigger()
    {
        // An unfiltered model-wide metadata loop removing precision and scale
        // clears the earlier HasPrecision configuration.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(o => o.Price).HasPrecision(18, 4);
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                foreach (var p in entityType.GetProperties())
                {
                    p.SetPrecision(null);
                    p.SetScale(null);
                }
            }
        }
    }
" + OrderEntityMarked + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }
    [Fact]
    public async Task TestCrime_HasColumnOrderOnly_ShouldTrigger()
    {
        // HasColumnOrder configures column order, not precision — it must not
        // suppress LC049.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(o => o.Price).HasColumnOrder(0);
        }
    }
" + OrderEntityMarked + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_PropertySetAfterModelWideRemoval_ShouldNotTrigger()
    {
        // A model-wide removal clears precision and scale; a later
        // property-level HasPrecision restores both facets — write order wins.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                foreach (var p in entityType.GetProperties())
                {
                    p.SetPrecision(null);
                    p.SetScale(null);
                }
            }
            modelBuilder.Entity<Order>().Property(o => o.Price).HasPrecision(18, 4);
        }
    }
" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_PropertyRemovalAfterModelWideSet_ShouldTrigger()
    {
        // A resolvable model-wide set records facets, not an irreversible
        // opaque flag: a later property-level removal still defeats it.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                foreach (var p in entityType.GetProperties())
                {
                    p.SetPrecision(18);
                    p.SetScale(4);
                }
            }
            var prop = modelBuilder.Entity<Order>().Property(o => o.Price);
            prop.Metadata.SetPrecision(null);
            prop.Metadata.SetScale(null);
        }
    }
" + OrderEntityMarked + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_ModelWideRemovalDefeatsPrecisionAttribute_ShouldTrigger()
    {
        // [Precision(18, 4)] is defeated when a model-wide metadata loop
        // removes both facets it supplies.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                foreach (var p in entityType.GetProperties())
                {
                    p.SetPrecision(null);
                    p.SetScale(null);
                }
            }
        }
    }

    public class Order
    {
        public int Id { get; set; }
        [Microsoft.EntityFrameworkCore.Precision(18, 4)]
        public decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_AssemblyLocalResolvesToOtherAssembly_ShouldNotTrigger()
    {
        // var asm = typeof(string).Assembly resolves to corlib, so the
        // precision-clearing configuration in this assembly is never applied.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(o => o.Price).HasPrecision(18, 4);
            var asm = typeof(string).Assembly;
            modelBuilder.ApplyConfigurationsFromAssembly(asm);
        }
    }

    public class OrderConfig : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
            var p = builder.Property(o => o.Price);
            p.Metadata.SetPrecision(null);
            p.Metadata.SetScale(null);
        }
    }
" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_NewShadowedPropertyConfiguredOnBase_ShouldNotTrigger()
    {
        // Order declares `new decimal Price`, hiding BaseOrder.Price, but EF
        // keeps the shared base mapping: configuring
        // Entity<BaseOrder>().Property(p => p.Price) covers Order.Price.
        var test = Usings + Mocks + @"
        public DbSet<BaseOrder> Bases { get; set; }
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<BaseOrder>().Property(p => p.Price).HasPrecision(18, 4);
        }
    }

    public class BaseOrder
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }

    public class Order : BaseOrder
    {
        public new decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_InterfaceTypedApplyConfiguration_ShouldNotTrigger()
    {
        // An injected IEntityTypeConfiguration<Order> hides the concrete
        // implementation (a generic PriceConfiguration<T> constructed for
        // Order): EF still runs its Configure, so the entity is opaquely
        // configured.
        var test = Usings + Mocks + @"
        private readonly IEntityTypeConfiguration<Order> _config;
        public MyDbContext(IEntityTypeConfiguration<Order> config) { _config = config; }
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfiguration(_config);
        }
    }

    public class PriceConfiguration<T> : IEntityTypeConfiguration<T> where T : class
    {
        public void Configure(EntityTypeBuilder<T> builder) {}
    }
" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_UnparseableModelWideFilter_ShouldNotTrigger()
    {
        // Where(p => p.Name.StartsWith(""Tax"")) selects a subset: the removal
        // must not erase Price's configuration globally.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(o => o.Price).HasPrecision(18, 4);
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                foreach (var p in entityType.GetProperties()
                             .Where(p => p.Name.StartsWith(""Tax"")))
                {
                    p.SetPrecision(null);
                    p.SetScale(null);
                }
            }
        }
    }
" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_ModelWideSetAfterPropertyRemoval_ShouldNotTrigger()
    {
        // A model-wide set supersedes an earlier per-property removal: EF
        // applies writes in order, so Price ends configured.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var prop = modelBuilder.Entity<Order>().Property(o => o.Price);
            prop.Metadata.SetPrecision(null);
            prop.Metadata.SetScale(null);
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                foreach (var p in entityType.GetProperties())
                {
                    p.SetPrecision(18);
                    p.SetScale(4);
                }
            }
        }
    }
" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_GlobalRemovalAfterRestoration_ShouldTrigger()
    {
        // Global removal → property set → global removal: the second removal
        // invalidates the restoration, so Price ends unconfigured.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                foreach (var p in entityType.GetProperties())
                {
                    p.SetPrecision(null);
                    p.SetScale(null);
                }
            }
            modelBuilder.Entity<Order>().Property(o => o.Price).HasPrecision(18, 4);
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                foreach (var p in entityType.GetProperties())
                {
                    p.SetPrecision(null);
                    p.SetScale(null);
                }
            }
        }
    }
" + OrderEntityMarked + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_GenericHelperForwardsTypeParameter_ShouldNotTrigger()
    {
        // Configure<Order>(b) → Inner<T>(b): the callee's type argument is the
        // caller's parameter, already bound to Order. Entity<T>() inside Inner
        // configures Order.Price — not an ambiguous name.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
        public DbSet<Invoice> Invoices { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            Configure<Order>(modelBuilder);
        }

        private static void Configure<T>(ModelBuilder b) where T : class
        {
            Inner<T>(b);
        }

        private static void Inner<U>(ModelBuilder b) where U : class
        {
            b.Entity<U>().Property(""Price"").HasPrecision(18, 4);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }

    public class Invoice
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_OwnedUsagePartialRemovalKeepsSurvivingFacet_ShouldNotTrigger()
    {
        // The attribute-applied configuration sets precision and scale on
        // Money.Amount; the usage removes only precision — the scale facet
        // survives and still configures the column.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().OwnsOne(o => o.Total, b =>
                b.Property(m => m.Amount).Metadata.SetPrecision(null));
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
    }

    [Microsoft.EntityFrameworkCore.EntityTypeConfiguration(typeof(MoneyConfig))]
    public class Money
    {
        public decimal Amount { get; set; }
    }

    public class MoneyConfig : IEntityTypeConfiguration<Money>
    {
        public void Configure(EntityTypeBuilder<Money> builder)
        {
            builder.Property(m => m.Amount).HasPrecision(18, 4);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_OwnsOneAfterIgnoreRemapsOwnedType_ShouldTrigger()
    {
        // Ignore<Money>() followed by OwnsOne reintroduces Money: its
        // unconfigured decimal still warns.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Ignore<Money>();
            modelBuilder.Entity<Order>().OwnsOne(o => o.Total);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
    }

    public class Money
    {
        public decimal {|LC049:Amount|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_PredicateOnBaseType_AppliesWholeAssembly()
    {
        // t => t.BaseType == typeof(BaseConfig) selects subclasses, not
        // BaseConfig itself: unanalyzable, so the whole assembly applies and
        // OrderConfig configures Order.Price.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfigurationsFromAssembly(
                typeof(OrderConfig).Assembly, t => t.BaseType == typeof(BaseConfig));
        }
    }

    public abstract class BaseConfig { }

    public class OrderConfig : BaseConfig, IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.Property(o => o.Price).HasPrecision(18, 4);
        }
    }
" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_EntityCallbackReturnsModelBuilder_ShouldTrigger()
    {
        // Entity<T>(Action) returns the same ModelBuilder: mb aliases the model
        // builder, so mb.Entity<Invoice>() configures Invoice — Order.Price
        // stays unconfigured.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
        public DbSet<Invoice> Invoices { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var mb = modelBuilder.Entity<Order>(e => { });
            mb.Entity<Invoice>().Property(x => x.Price).HasPrecision(18, 4);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }

    public class Invoice
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_ConventionBuilderEscapesToUnreadableHelper_ShouldNotTrigger()
    {
        // A delegate field invoked with the convention builder hides arbitrary
        // configuration (e.g. Properties<decimal>().HavePrecision): the model
        // is unknown, not unconfigured.
        var test = Usings + Mocks + @"
        private readonly System.Action<ModelConfigurationBuilder> _conventions;
        public MyDbContext(System.Action<ModelConfigurationBuilder> conventions)
        {
            _conventions = conventions;
        }
        public DbSet<Order> Orders { get; set; }

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            _conventions(configurationBuilder);
        }
    }
" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }
    [Fact]
    public async Task TestInnocent_OwnsOneToJson_ShouldNotTrigger()
    {
        // ToJson() serializes the owned type into a JSON column — its decimals
        // never map to decimal(18,2).
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().OwnsOne(o => o.Total, b => b.ToJson());
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
    }

    public class Money
    {
        public decimal Amount { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_OwnedTypeWithScalarConversion_ShouldNotTrigger()
    {
        // An explicit HasConversion on the navigation property maps Money as a
        // scalar — EF creates no owned entity or Amount column.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(o => o.Total)
                .HasConversion<MoneyConverter>().HasPrecision(18, 4);
        }
    }

    public class MoneyConverter { }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
    }

    [Microsoft.EntityFrameworkCore.Owned]
    public class Money
    {
        public decimal Amount { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_OwnedUsageDefeatedByGlobalRemoval_ShouldTrigger()
    {
        // A model-wide removal clears the facets an owned usage configured.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().OwnsOne(o => o.Total, b =>
                b.Property(m => m.Amount).HasPrecision(18, 4));
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                foreach (var p in entityType.GetProperties())
                {
                    p.SetPrecision(null);
                    p.SetScale(null);
                }
            }
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
    }

    public class Money
    {
        public decimal {|LC049:Amount|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_DetachedBulkRemovalKeepsBaseAttribute_ShouldNotTrigger()
    {
        // Order.HasBaseType(null) detaches it from BaseOrder: iterating
        // Order's metadata does not remove facets from the mapped base's
        // shared property, so [Precision] on BaseOrder.Price still applies.
        // Order's own mapping loses precision and warns once.
        var test = Usings + Mocks + @"
        public DbSet<BaseOrder> Bases { get; set; }
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().HasBaseType((Type)null);
            foreach (var p in modelBuilder.Entity<Order>().Metadata.GetProperties())
            {
                p.SetPrecision(null);
                p.SetScale(null);
            }
        }
    }

    public class BaseOrder
    {
        public int Id { get; set; }
        [Microsoft.EntityFrameworkCore.Precision(18, 4)]
        public decimal {|LC049:Price|} { get; set; }
    }

    public class Order : BaseOrder
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }


    [Fact]
    public async Task TestInnocent_OwnedBuilderLocalToJson_ShouldNotTrigger()
    {
        // var owned = ...OwnsOne(o => o.Total); owned.ToJson() — the local
        // carries the owned context; the JSON mapping still applies.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var owned = modelBuilder.Entity<Order>().OwnsOne(o => o.Total);
            owned.ToJson();
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
    }

    public class Money
    {
        public decimal Amount { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_IgnoredBaseDoesNotShareConfiguration_ShouldTrigger()
    {
        // Ignore<Base>() drops the base from the model: A and B map inherited
        // properties independently, so configuring A.Price leaves B.Price
        // unconfigured.
        var test = Usings + Mocks + @"
        public DbSet<Base> Bases { get; set; }
        public DbSet<A> As { get; set; }
        public DbSet<B> Bs { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Ignore<Base>();
            modelBuilder.Entity<A>().Property(o => o.Price).HasPrecision(18, 4);
        }
    }

    public class Base
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }

    public class A : Base { }
    public class B : Base { }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_EntityWideSetAfterGlobalRemoval_ShouldNotTrigger()
    {
        // A model-wide removal followed by an entity-wide setter restores the
        // facets for that entity's properties.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                foreach (var p in entityType.GetProperties())
                {
                    p.SetPrecision(null);
                    p.SetScale(null);
                }
            }
            foreach (var p in modelBuilder.Entity<Order>().Metadata.GetProperties())
            {
                p.SetPrecision(18);
                p.SetScale(4);
            }
        }
    }
" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_IgnoredThenRecreatedOwnsOneLosesJson_ShouldTrigger()
    {
        // ToJson → Ignore(Total) → OwnsOne(Total): EF recreates a relational
        // mapping, so the unconfigured decimal warns.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().OwnsOne(o => o.Total, b => b.ToJson());
            modelBuilder.Entity<Order>().Ignore(o => o.Total);
            modelBuilder.Entity<Order>().OwnsOne(o => o.Total);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
    }

    public class Money
    {
        public decimal {|LC049:Amount|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_ConfigBuilderMetadataIterationScopedToEntity_ShouldTrigger()
    {
        // builder.Metadata.GetProperties() inside IEntityTypeConfiguration<Order>
        // iterates Order's metadata only — Invoice's decimals stay unconfigured.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
        public DbSet<Invoice> Invoices { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfiguration(new OrderConfig());
        }
    }

    public class OrderConfig : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
            foreach (var p in builder.Metadata.GetProperties())
            {
                p.SetPrecision(18);
                p.SetScale(4);
            }
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }

    public class Invoice
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_ToJsonInMethodGroupCallback_ShouldNotTrigger()
    {
        // OwnsOne(o => o.Total, ConfigureTotal) where ConfigureTotal calls
        // builder.ToJson() — the callback parameter is the owned builder.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().OwnsOne(o => o.Total, ConfigureTotal);
        }

        private static void ConfigureTotal(OwnedNavigationBuilder<Order, Money> builder)
        {
            builder.ToJson();
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
    }

    public class Money
    {
        public decimal Amount { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_NestedOwnedInsideJsonUsage_ShouldNotTrigger()
    {
        // Details is ToJson()'d, so the nested [Owned] Cost type lives inside
        // the same JSON column — its decimals need no precision.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().OwnsOne(o => o.Details, b => b.ToJson());
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Details Details { get; set; }
    }

    public class Details
    {
        public Cost Cost { get; set; }
    }

    [Microsoft.EntityFrameworkCore.Owned]
    public class Cost
    {
        public decimal Amount { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_LoopGuardedRemovalKeepsOtherProperties_ShouldNotTrigger()
    {
        // if (p.Name == "Tax") inside the loop filters the removal: Price
        // keeps its HasPrecision configuration.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(o => o.Price).HasPrecision(18, 4);
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                foreach (var p in entityType.GetProperties())
                {
                    if (p.Name == ""Tax"")
                    {
                        p.SetPrecision(null);
                        p.SetScale(null);
                    }
                }
            }
        }
    }
" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_UnparseableLoopGuardBlocksRemoval_ShouldNotTrigger()
    {
        // if (p.Name.StartsWith("Tax")) selects a subset we cannot name:
        // conservatively record nothing rather than a global removal.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(o => o.Price).HasPrecision(18, 4);
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                foreach (var p in entityType.GetProperties())
                {
                    if (p.Name.StartsWith(""Tax""))
                    {
                        p.SetPrecision(null);
                        p.SetScale(null);
                    }
                }
            }
        }
    }
" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_DetachedEntityIgnoresBaseRemovals_ShouldNotTrigger()
    {
        // Derived is detached: removing facets through Base's metadata does
        // not defeat the attribute on Derived's independent mapping.
        var test = Usings + Mocks + @"
        public DbSet<Base> Bases { get; set; }
        public DbSet<Derived> Deriveds { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Derived>().HasBaseType((Type)null);
            foreach (var p in modelBuilder.Entity<Base>().Metadata.GetProperties())
            {
                p.SetPrecision(null);
                p.SetScale(null);
            }
        }
    }

    public class Base
    {
        public int Id { get; set; }
        [Microsoft.EntityFrameworkCore.Precision(18, 4)]
        public decimal {|LC049:Price|} { get; set; }
    }

    public class Derived : Base
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_IgnoredOwnsOneDoesNotExpandNested_ShouldNotTrigger()
    {
        // OwnsOne(Details) then Ignore(Details): the owned mapping is gone, so
        // the nested [Owned] Cost type is never discovered.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().OwnsOne(o => o.Details);
            modelBuilder.Entity<Order>().Ignore(o => o.Details);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Details Details { get; set; }
    }

    public class Details
    {
        public Cost Cost { get; set; }
    }

    [Microsoft.EntityFrameworkCore.Owned]
    public class Cost
    {
        public decimal Amount { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_GenericBaseContextConventions_ShouldNotTrigger()
    {
        // BaseContext<TValue>.ConfigureConventions with Properties<TValue>()
        // resolves TValue through the constructed base: BaseContext<decimal>
        // configures every decimal property.
        var test = Usings + Mocks + @"
    }

    public abstract class BaseContext<TValue> : DbContext
    {
        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            configurationBuilder.Properties<TValue>().HavePrecision(18, 4);
        }
    }

    public class DerivedContext : BaseContext<decimal>
    {
        public DbSet<Order> Orders { get; set; }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }
    [Fact]
    public async Task TestInnocent_ElseBranchGuardDoesNotRemoveNamed_ShouldNotTrigger()
    {
        // Setters in the else of if (p.Name == "Price") target the complement;
        // treating them as filtered to Price would wrongly erase its config.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(o => o.Price).HasPrecision(18, 4);
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                foreach (var p in entityType.GetProperties())
                {
                    if (p.Name == ""Price"")
                    {
                    }
                    else
                    {
                        p.SetPrecision(null);
                        p.SetScale(null);
                    }
                }
            }
        }
    }
" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_GenericBaseApplyConfiguration_ShouldNotTrigger()
    {
        // BaseContext<T>.OnModelCreating applies PriceConfiguration<T>;
        // DerivedContext : BaseContext<Order> binds T to Order.
        var test = Usings + Mocks + @"
    }

    public class PriceConfiguration<T> : IEntityTypeConfiguration<T> where T : class
    {
        public void Configure(EntityTypeBuilder<T> builder)
        {
            builder.Property(""Price"").HasPrecision(18, 4);
        }
    }

    public abstract class BaseContext<T> : DbContext where T : class
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfiguration(new PriceConfiguration<T>());
        }
    }

    public class DerivedContext : BaseContext<Order>
    {
        public DbSet<Order> Orders { get; set; }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_IgnoreAnySkipsImplicitOwnedNavigation_ShouldNotTrigger()
    {
        // IgnoreAny<Money>() removes the type from convention discovery, so the
        // implicit [Owned] navigation never materializes.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            configurationBuilder.IgnoreAny<Money>();
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Money { get; set; }
    }

    [Microsoft.EntityFrameworkCore.Owned]
    public class Money
    {
        public decimal Amount { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_DelegateFieldCallback_ShouldNotTrigger()
    {
        // A field holding an Action<EntityTypeBuilder<Order>> is an unreadable
        // callback: the entity is conservatively configured.
        var test = Usings + Mocks + @"
        private readonly System.Action<EntityTypeBuilder<Order>> _configureOrder;

        public MyDbContext(System.Action<EntityTypeBuilder<Order>> configureOrder)
        {
            _configureOrder = configureOrder;
        }

        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>(_configureOrder);
        }
    }
" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_FactoryReturnedBuilder_ShouldNotTrigger()
    {
        // GetOrderBuilder(modelBuilder) returns modelBuilder.Entity<Order>();
        // the returned builder carries the model's provenance.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            GetOrderBuilder(modelBuilder).Property(o => o.Price).HasPrecision(18, 4);
        }

        private static EntityTypeBuilder<Order> GetOrderBuilder(ModelBuilder builder)
        {
            return builder.Entity<Order>();
        }
    }
" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_ScalarConversionConventionSkipsOwned_ShouldNotTrigger()
    {
        // Properties<Money>().HaveConversion<C>() maps Money as a scalar: EF
        // creates no owned entity, so Amount needs no precision.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            configurationBuilder.Properties<Money>().HaveConversion<string>();
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
    }

    [Microsoft.EntityFrameworkCore.Owned]
    public class Money
    {
        public decimal Amount { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_BulkRemovalPropagatesToDerived_ShouldTrigger()
    {
        // Iterating Entity<Base>().Metadata clears facets on the shared
        // property — including Derived's view of it.
        var test = Usings + Mocks + @"
        public DbSet<Derived> Deriveds { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Derived>().Property(x => x.Price).HasPrecision(18, 4);
            foreach (var p in modelBuilder.Entity<Base>().Metadata.GetProperties())
            {
                p.SetPrecision(null);
                p.SetScale(null);
            }
        }
    }

    public class Base
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }

    public class Derived : Base
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }


    [Fact]
    public async Task TestInnocent_RecursiveFactoryTerminates_ShouldNotTrigger()
    {
        // A recursive factory must not overflow the analyzer; its terminating
        // return carries the model's builder.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            GetBuilder(modelBuilder, 3).Property(o => o.Price).HasPrecision(18, 4);
        }

        private static EntityTypeBuilder<Order> GetBuilder(ModelBuilder builder, int n)
        {
            if (n > 0)
                return GetBuilder(builder, n - 1);
            return builder.Entity<Order>();
        }
    }
" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_GenericHelperEntitySubstitution_ShouldNotTrigger()
    {
        // Configure<T>(b) configures Entity<Ledger<T>>; called as
        // Configure<int>(modelBuilder) it binds Ledger<int>.
        var test = Usings + Mocks + @"
        public DbSet<Ledger<int>> Ledgers { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            Configure<int>(modelBuilder);
        }

        private static void Configure<T>(ModelBuilder builder)
        {
            builder.Entity<Ledger<T>>().Property(x => x.Price).HasPrecision(18, 4);
        }
    }

    public class Ledger<T>
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_UnusedOwnedRegistrationDoesNotExpand_ShouldNotTrigger()
    {
        // Owned<Money>() registers the convention but maps no ownerless
        // entity; its [Owned] Details navigation is never discovered.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Owned<Money>();
        }
    }

    public class Order
    {
        public int Id { get; set; }
    }

    public class Money
    {
        public Details Details { get; set; }
    }

    [Microsoft.EntityFrameworkCore.Owned]
    public class Details
    {
        public decimal Amount { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_ConditionalAccessPrecision_ShouldNotTrigger()
    {
        // Property(...)?.HasPrecision(18, 4) configures the property through
        // the conditional access.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(o => o.Price)?.HasPrecision(18, 4);
        }
    }
" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_HiddenBaseAttribute_ShouldNotTrigger()
    {
        // Derived's `new` Price hides the base member, but EF keeps the shared
        // mapping: [Precision] on Base.Price still configures the column.
        var test = Usings + Mocks + @"
        public DbSet<Derived> Deriveds { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Base>();
        }
    }

    public class Base
    {
        public int Id { get; set; }
        [Microsoft.EntityFrameworkCore.Precision(18, 4)]
        public decimal Price { get; set; }
    }

    public class Derived : Base
    {
        public new decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_NamedArgumentStaticExtension_ShouldNotTrigger()
    {
        // Named arguments reorder the builder away from position zero.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            RelationalPropertyBuilderExtensions.HasColumnType(
                typeName: ""decimal(18,4)"",
                propertyBuilder: modelBuilder.Entity<Order>().Property(o => o.Price));
        }
    }
" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_ToJsonNullRemovesSuppression_ShouldTrigger()
    {
        // ToJson() then ToJson(null): the JSON container annotation is
        // removed, so the owned decimals map relationally again.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var owned = modelBuilder.Entity<Order>().OwnsOne(o => o.Total);
            owned.ToJson();
            owned.ToJson((string)null);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
    }

    public class Money
    {
        public decimal {|LC049:Amount|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }
    [Fact]
    public async Task TestCrime_ConditionalAccessNonConfigStillWarns_ShouldTrigger()
    {
        // ?.IsRequired() is not a precision call — and must not hang the
        // analyzer on the member-binding root walk.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(o => o.Price)?.IsRequired();
        }
    }
" + OrderEntityMarked + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_InlineCallbackMetadataIterationScopesToEntity_ShouldTrigger()
    {
        // e.Metadata.GetProperties() inside Entity<Order>(e => ...) scopes to
        // Order — Invoice's unconfigured decimal still warns.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
        public DbSet<Invoice> Invoices { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>(e =>
            {
                foreach (var p in e.Metadata.GetProperties())
                {
                    p.SetPrecision(18);
                    p.SetScale(4);
                }
            });
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }

    public class Invoice
    {
        public int Id { get; set; }
        public decimal {|LC049:Total|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_GenericFactoryReturnedBuilder_ShouldNotTrigger()
    {
        // GetBuilder<Order>(modelBuilder) returns builder.Entity<T>() with
        // T bound to Order.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            GetBuilder<Order>(modelBuilder).Property(o => o.Price).HasPrecision(18, 4);
        }

        private static EntityTypeBuilder<T> GetBuilder<T>(ModelBuilder builder)
            where T : class
        {
            return builder.Entity<T>();
        }
    }
" + OrderEntity + @"
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_BulkRestoreClearsDerivedMarkers_ShouldNotTrigger()
    {
        // Removing facets on Derived then restoring through Base's metadata
        // leaves the shared property configured.
        var test = Usings + Mocks + @"
        public DbSet<Derived> Deriveds { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Base>();
            var p = modelBuilder.Entity<Derived>().Property(x => x.Price);
            p.Metadata.SetPrecision(null);
            p.Metadata.SetScale(null);
            foreach (var prop in modelBuilder.Entity<Base>().Metadata.GetProperties())
            {
                prop.SetPrecision(18);
                prop.SetScale(4);
            }
        }
    }

    public class Base
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }

    public class Derived : Base
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_OwnedUsageKeepsSurvivingConvention_ShouldNotTrigger()
    {
        // A global decimal convention covers both usages; one usage's removal
        // (then HasColumnType) does not defeat the convention on the other.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            configurationBuilder.Properties<decimal>().HavePrecision(18, 4);
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().OwnsOne(o => o.Total, b =>
            {
                b.Property(m => m.Amount).Metadata.SetPrecision(null);
                b.Property(m => m.Amount).Metadata.SetScale(null);
                b.Property(m => m.Amount).HasColumnType(""money"");
            });
            modelBuilder.Entity<Order>().OwnsOne(o => o.Subtotal);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
        public Money Subtotal { get; set; }
    }

    public class Money
    {
        public decimal Amount { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_OwnedMetadataIterationDoesNotSuppressUnrelated()
    {
        var test = Usings + Mocks + @"
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().OwnsOne(o => o.Total, owned =>
            {
                foreach (var p in owned.OwnedEntityType.GetProperties())
                    p.SetPrecision(18);
            });
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
        public Money Total { get; set; }
        public Money Tax { get; set; }
    }

    public class Money
    {
        public decimal {|LC049:Amount|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_StoredSelectorConfiguresProperty()
    {
        var test = Usings + Mocks + @"
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            System.Linq.Expressions.Expression<Func<Order, decimal>> price = o => o.Price;
            modelBuilder.Entity<Order>().Property(price).HasPrecision(18, 4);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_FactoryReturnedBuilderKeepsEntity()
    {
        var test = Usings + Mocks + @"
        private static EntityTypeBuilder<Order> GetOrder(ModelBuilder b) => b.Entity<Order>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Invoice>();
            GetOrder(modelBuilder).Property(o => o.Price).HasPrecision(18, 4);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }

    public class Invoice
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_NotMappedBasePropertyDoesNotShareConfiguration()
    {
        var test = Usings + Mocks + @"
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Base>();
            modelBuilder.Entity<DerivedA>().Property(""Price"").HasPrecision(18, 4);
            modelBuilder.Entity<DerivedB>().Property(""Price"");
        }
    }

    public class Base
    {
        public int Id { get; set; }
        [NotMapped]
        public decimal {|LC049:Price|} { get; set; }
    }

    public class DerivedA : Base
    {
    }

    public class DerivedB : Base
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_FactoryLocalKeepsEntity()
    {
        var test = Usings + Mocks + @"
        public DbSet<Invoice> Invoices { get; set; }

        private static EntityTypeBuilder<Order> GetOrder(ModelBuilder b) => b.Entity<Order>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var order = GetOrder(modelBuilder);
            order.Property(o => o.Price).HasPrecision(18, 4);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }

    public class Invoice
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_QualifiedFactoryKeepsEntity()
    {
        var test = Usings + Mocks + @"
        public DbSet<Invoice> Invoices { get; set; }

        private EntityTypeBuilder<Order> GetOrder(ModelBuilder b) => b.Entity<Order>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            this.GetOrder(modelBuilder).Property(o => o.Price).HasPrecision(18, 4);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }

    public class Invoice
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_OwnedMetadataIterationHonorsWhereFilter()
    {
        var test = Usings + Mocks + @"
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().OwnsOne(o => o.Total, owned =>
            {
                foreach (var p in owned.OwnedEntityType.GetProperties().Where(p => p.Name == ""Net""))
                    p.SetPrecision(18);
            });
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
    }

    public class Money
    {
        public decimal Net { get; set; }
        public decimal {|LC049:Tax|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_StringLocalPropertyName()
    {
        var test = Usings + Mocks + @"
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var name = nameof(Order.Price);
            modelBuilder.Entity<Order>().Property(name).HasPrecision(18, 4);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_OwnedMetadataIterationCoversInherited()
    {
        var test = Usings + Mocks + @"
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().OwnsOne(o => o.Total, owned =>
            {
                foreach (var p in owned.OwnedEntityType.GetProperties())
                    p.SetPrecision(18);
            });
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
    }

    public class BaseMoney
    {
        public decimal Amount { get; set; }
    }

    public class Money : BaseMoney
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_GenericFactoryEntityResolution()
    {
        // GetBuilder<T>(b).Entity<T>() binds T to Order through the call's
        // type argument: the returned builder configures Order.
        var test = Usings + Mocks + @"
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            GetBuilder<Order>(modelBuilder).Property(o => o.Price).HasPrecision(18, 4);
        }
        private static EntityTypeBuilder<T> GetBuilder<T>(ModelBuilder b) where T : class => b.Entity<T>();
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_ModelWideIterationDoesNotCoverLaterEntity()
    {
        // GetEntityTypes() returns only entity types already in the model:
        // Invoice is added by Entity<Invoice>() after the loop, so its
        // decimals are not configured by it.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                foreach (var p in entityType.GetProperties())
                    p.SetPrecision(18);
            }
            modelBuilder.Entity<Invoice>();
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }

    public class Invoice
    {
        public int Id { get; set; }
        public decimal {|LC049:Total|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_MetadataValueConverter()
    {
        // p.SetValueConverter(...) on IMutableProperty supplies a conversion —
        // no decimal column exists to warn about.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                foreach (var p in entityType.GetProperties())
                    p.SetValueConverter(new object());
            }
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_StringEntityNameDoesNotBindClrType()
    {
        // Entity(""Order"") creates a shared-type entity named Order — it does
        // not bind to the CLR type TestNamespace.Order, so configuring it
        // leaves Order.Price unconfigured.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity(""Order"").Property(""Price"").HasPrecision(18, 4);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_ModelWideIterationCoversImplicitOwned()
    {
        // [Owned] navigations on a DbSet entity are discovered during model
        // initialization — before OnModelCreating — so a GetEntityTypes()
        // loop configures their decimals too.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                foreach (var p in entityType.GetProperties())
                    p.SetPrecision(18);
            }
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
    }

    [Owned]
    public class Money
    {
        public decimal Amount { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_HelperDeclaredEarlierStillConfiguresOwned()
    {
        // The helper is declared before OnModelCreating but executes at the
        // call site — after the OwnsOne registration — so its model-wide
        // write covers the owned usage.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        private static void ConfigureAll(ModelBuilder modelBuilder)
        {
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                foreach (var p in entityType.GetProperties())
                    p.SetPrecision(18);
            }
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().OwnsOne(o => o.Total);
            ConfigureAll(modelBuilder);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
    }

    public class Money
    {
        public decimal Amount { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_OwnsOneAfterIgnoreResetsReplayHistory()
    {
        // OwnsOne → model-wide write → Ignore(nav) → OwnsOne: the recreated
        // mapping postdates the write, so it is not covered.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().OwnsOne(o => o.Total);
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                foreach (var p in entityType.GetProperties())
                    p.SetPrecision(18);
            }
            modelBuilder.Entity<Order>().Ignore(o => o.Total);
            modelBuilder.Entity<Order>().OwnsOne(o => o.Total);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
    }

    public class Money
    {
        public decimal {|LC049:Amount|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_SharedTypeMetadataIterationDoesNotSuppressClr()
    {
        // Entity(""Shared"") is a property-bag entity: iterating its metadata
        // configures no CLR property, so Order.Price still warns.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            foreach (var p in modelBuilder.Entity(""Shared"").Metadata.GetProperties())
                p.SetPrecision(18);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_BulkIterationThenIgnoreThenReintroduce()
    {
        // EF discards a property's metadata when it is ignored; the recreated
        // Property() mapping carries no precision even though an earlier
        // GetProperties() loop set it.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                foreach (var p in entityType.GetProperties())
                    p.SetPrecision(18);
            }
            modelBuilder.Entity<Order>().Ignore(o => o.Price);
            modelBuilder.Entity<Order>().Property(o => o.Price);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_RepeatedOwnsOneKeepsBulkWrite()
    {
        // A second OwnsOne on an existing navigation does not recreate the
        // mapping: the model-wide write between the calls still applies.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().OwnsOne(o => o.Total);
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                foreach (var p in entityType.GetProperties())
                    p.SetPrecision(18);
            }
            modelBuilder.Entity<Order>().OwnsOne(o => o.Total);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
    }

    public class Money
    {
        public decimal Amount { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_NamedArgumentOwnsOne()
    {
        // OwnsOne(navigationName: ..., ownedType: ...) binds by parameter:
        // the owned type's unconfigured decimals still warn.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().OwnsOne(navigationName: ""Total"", ownedType: typeof(Money));
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
    }

    public class Money
    {
        public decimal {|LC049:Amount|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_DerivedNotMappedAttribute()
    {
        // A custom attribute derived from NotMappedAttribute excludes the
        // property from the model the same way.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
        }
    }

    public class TransientAttribute : System.ComponentModel.DataAnnotations.Schema.NotMappedAttribute {}

    public class Order
    {
        public int Id { get; set; }
        [Transient]
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_InvokedAnonymousMethodDelegate()
    {
        // Action configure = delegate { ... }; configure() runs the body at
        // the invocation site, so the precision applies.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var price = modelBuilder.Entity<Order>().Property(o => o.Price);
            Action configure = delegate { price.HasPrecision(18, 4); };
            configure();
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_IgnoredBeforeBulkThenReintroduced()
    {
        // Price is ignored before the GetProperties() loop runs, so EF never
        // includes it in the iteration; the recreated Property() mapping has
        // no precision.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Ignore(o => o.Price);
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                foreach (var p in entityType.GetProperties())
                    p.SetPrecision(18);
            }
            modelBuilder.Entity<Order>().Property(o => o.Price);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_UseModelSuppliedModel()
    {
        // UseModel replaces the model EF would build through OnModelCreating:
        // the supplied model's configuration is opaque, so no warning.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            optionsBuilder.UseModel(CreateModel());
        }

        private static Microsoft.EntityFrameworkCore.Metadata.IModel CreateModel() => null;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_HelperPropertyNameParameter()
    {
        // The helper's propertyName parameter carries the caller's
        // nameof(Order.Price) argument.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        private static void ConfigureMoney(EntityTypeBuilder<Order> builder, string propertyName)
        {
            builder.Property<decimal>(propertyName).HasPrecision(18, 4);
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            ConfigureMoney(modelBuilder.Entity<Order>(), nameof(Order.Price));
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_CastReceiverPreservesProvenance()
    {
        // ((EntityTypeBuilder)b.Entity<Order>()) keeps the builder's
        // provenance through the reference cast.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            ((EntityTypeBuilder)modelBuilder.Entity<Order>())
                .Property<decimal>(nameof(Order.Price)).HasPrecision(18, 4);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_OwnedIgnoreClearsRemovalMarkers()
    {
        // Ignore discards the property's mapping; the recreated Property()
        // reapplies its [Precision] attribute, so stale removal markers must
        // not suppress it.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var owned = modelBuilder.Entity<Order>().OwnsOne(o => o.Total);
            owned.Property(m => m.Amount).Metadata.SetPrecision(null);
            owned.Property(m => m.Amount).Metadata.SetScale(null);
            owned.Ignore(m => m.Amount);
            owned.Property(m => m.Amount);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
    }

    public class Money
    {
        [Precision(18, 4)]
        public decimal Amount { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_SelfAssignmentFactoryCall()
    {
        // modelBuilder = Identity(modelBuilder) resolves the argument against
        // the pre-assignment state; the factory must not re-enter itself.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        private static ModelBuilder Identity(ModelBuilder b) => b;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder = Identity(modelBuilder);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_CrossFileHelperPropertyName()
    {
        // The helper lives in another file: its propertyName parameter binds
        // the caller's nameof(Order.Price) argument.
        var test = new Microsoft.CodeAnalysis.CSharp.Testing.CSharpAnalyzerTest<
            LinqContraband.Analyzers.LC049_DecimalMissingPrecision.DecimalMissingPrecisionAnalyzer,
            Microsoft.CodeAnalysis.Testing.Verifiers.XUnitVerifier>();

        test.TestState.Sources.Add(Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            OrderConfiguration.ConfigureMoney(modelBuilder.Entity<Order>(), nameof(Order.Price));
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}");

        test.TestState.Sources.Add(Usings + @"
    public static class OrderConfiguration
    {
        public static void ConfigureMoney(EntityTypeBuilder<Order> builder, string propertyName)
        {
            builder.Property<decimal>(propertyName).HasPrecision(18, 4);
        }
    }
");

        await test.RunAsync();
    }

    [Fact]
    public async Task TestInnocent_RegisteredConventionIsOpaque()
    {
        // Conventions.Add registers a convention EF runs at model
        // finalization; its configuration is opaque to the scan.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            configurationBuilder.Conventions.Add(_ => new DecimalPrecisionConvention());
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
        }
    }

    public class DecimalPrecisionConvention {}

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_OwnedRegistrationWithoutNavigation()
    {
        // Owned<Money>() registers a convention only: with no navigation
        // mapping it, EF creates no owned entity and no columns.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Owned<Money>();
        }
    }

    public class Order
    {
        public int Id { get; set; }
    }

    [EntityTypeConfiguration<MoneyConfiguration, Money>]
    public class Money
    {
        public decimal Amount { get; set; }
    }

    public class MoneyConfiguration : IEntityTypeConfiguration<Money>
    {
        public void Configure(EntityTypeBuilder<Money> builder) {}
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_PrecisionAnnotation()
    {
        // HasAnnotation(""Precision"", 18) writes the same annotation the
        // fluent setter does.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(o => o.Price)
                .HasAnnotation(""Precision"", 18)
                .HasAnnotation(""Scale"", 4);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_RemovedPrecisionAnnotation()
    {
        // HasAnnotation(""Precision"", null) removes the annotation: the
        // property falls back to the implicit decimal(18,2) mapping.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(o => o.Price)
                .HasAnnotation(""Precision"", null);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_IgnoreAnyBeforeBulkThenReintroduced()
    {
        // ConfigureConventions runs before OnModelCreating: IgnoreAny<decimal>()
        // excludes Price from the metadata loop, and the recreated Property()
        // mapping has no precision.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            configurationBuilder.IgnoreAny<decimal>();
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                foreach (var p in entityType.GetProperties())
                    p.SetPrecision(18);
            }
            modelBuilder.Entity<Order>().Property(o => o.Price);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_OwnedPropertyRecreatedAfterModelWideWrite()
    {
        // The owned navigation exists before the model-wide loop, but Amount
        // is ignored and reintroduced afterward: the earlier write never saw
        // the recreated mapping.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var owned = modelBuilder.Entity<Order>().OwnsOne(o => o.Total);
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                foreach (var p in entityType.GetProperties())
                    p.SetPrecision(18);
            }
            owned.Ignore(m => m.Amount);
            owned.Property(m => m.Amount);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public Money Total { get; set; }
    }

    public class Money
    {
        public decimal {|LC049:Amount|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_CastInitializerPreservesProvenance()
    {
        // var price = (PropertyBuilder)b.Entity<Order>().Property(...) keeps
        // the builder's provenance through the reference cast.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var price = (PropertyBuilder)modelBuilder.Entity<Order>().Property(o => o.Price);
            price.HasPrecision(18, 4);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_NestedEntityDisplayNameDoesNotBind()
    {
        // EF names the nested entity Namespace.Outer+Order; the C# display
        // form names a different shared-type entity, so its configuration
        // does not cover the CLR entity.
        var test = Usings + Mocks + @"
        public DbSet<Outer.Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            foreach (var p in modelBuilder.Entity(""TestNamespace.Outer.Order"").Metadata.GetProperties())
                p.SetPrecision(18);
        }
    }

    public class Outer
    {
        public class Order
        {
            public int Id { get; set; }
            public decimal {|LC049:Price|} { get; set; }
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_FilteredEntityLoopRemoval()
    {
        // The entity filter scopes the removal to Order: SetPrecision(null)
        // inside the filtered loop strips only Order's precision, so Order
        // warns while Other keeps its own configuration.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
        public DbSet<Other> Others { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Other>().Property(o => o.Amount).HasPrecision(18, 4);
            foreach (var e in modelBuilder.Model.GetEntityTypes().Where(e => e.ClrType == typeof(Order)))
            {
                foreach (var p in e.GetProperties())
                    p.SetPrecision(null);
            }
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }

    public class Other
    {
        public int Id { get; set; }
        public decimal Amount { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_FilteredEntityLoopSet()
    {
        // SetPrecision inside the filtered loop configures only Order; Other
        // is configured separately, so nothing warns.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }
        public DbSet<Other> Others { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Other>().Property(o => o.Amount).HasPrecision(18, 4);
            foreach (var e in modelBuilder.Model.GetEntityTypes().Where(e => e.ClrType == typeof(Order)))
            {
                foreach (var p in e.GetProperties())
                    p.SetPrecision(18);
            }
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }

    public class Other
    {
        public int Id { get; set; }
        public decimal Amount { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_SelfAssignmentFactory()
    {
        // modelBuilder = Identity(modelBuilder) resolves the argument against
        // the state before the assignment; configuration after it still counts.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        private static ModelBuilder Identity(ModelBuilder builder) => builder;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder = Identity(modelBuilder);
            modelBuilder.Entity<Order>().Property(o => o.Price).HasPrecision(18, 4);
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_SparseOnlyConfiguration()
    {
        // IsSparse is a storage facet, not precision: the property still maps
        // with the implicit decimal(18,2).
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(o => o.Price).IsSparse();
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_NamedArgumentAnnotationRemoval()
    {
        // HasAnnotation(value: null, annotation: ""Precision"") removes the
        // precision annotation; the reordered named arguments must still bind.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(o => o.Price)
                .HasAnnotation(value: null, annotation: ""Precision"");
        }
    }

    public class Order
    {
        public int Id { get; set; }
        [Precision(18)]
        public decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_InvokedDelegateUsesCallSiteState()
    {
        // The stored delegate runs at its invocation site: by then p holds the
        // Tax builder, so only Tax is configured and Price still warns.
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var p = modelBuilder.Entity<Order>().Property(o => o.Price);
            Action configure = () => p.HasPrecision(18, 4);
            p = modelBuilder.Entity<Order>().Property(o => o.Tax);
            configure();
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
        public decimal Tax { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestInnocent_ForwardedNameAcrossHelpers()
    {
        // ConfigureMoney forwards its name parameter to ConfigurePrice; the
        // binding resolves through both helper scopes to nameof(Order.Price).
        var test = Usings + Mocks + @"
        public DbSet<Order> Orders { get; set; }

        private static void ConfigureMoney(ModelBuilder builder, string name)
        {
            ConfigurePrice(builder, name);
        }

        private static void ConfigurePrice(ModelBuilder builder, string name)
        {
            builder.Entity<Order>().Property<decimal>(name).HasPrecision(18, 4);
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            ConfigureMoney(modelBuilder, nameof(Order.Price));
        }
    }

    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TestCrime_NotMappedEntityRerunDoesNotRestore()
    {
        // [EntityTypeConfiguration] on a [NotMapped] entity runs once — at the
        // first explicit Entity<Order>() mapping. A later Entity<Order>() is a
        // lookup, not a remap, so the removal stands and Price warns.
        var test = Usings + Mocks + @"
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>();
            modelBuilder.Entity<Order>().Property(o => o.Price).HasColumnType(null);
            modelBuilder.Entity<Order>();
        }
    }

    public class OrderConfiguration : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.Property(o => o.Price).HasColumnType(""decimal(18,4)"");
        }
    }

    [NotMapped]
    [EntityTypeConfiguration(typeof(OrderConfiguration))]
    public class Order
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

}
