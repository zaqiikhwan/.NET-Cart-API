#nullable enable

using CartApi.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace CartApi.Infrastructure.Migrations;

[DbContext(typeof(CartDbContext))]
[Migration("20261219000000_InitialCreate")]
public partial class InitialCreate
{
    protected override void BuildTargetModel(ModelBuilder modelBuilder)
    {
        modelBuilder.HasAnnotation("ProductVersion", "10.0.16");

        modelBuilder.Entity("CartApi.Infrastructure.CartItemRecord", b =>
        {
            b.Property<string>("UserId")
                .HasColumnType("TEXT");

            b.Property<string>("ProductId")
                .HasColumnType("TEXT");

            b.Property<int>("Quantity")
                .HasColumnType("INTEGER");

            b.Property<decimal>("UnitPrice")
                .HasColumnType("TEXT");

            b.HasKey("UserId", "ProductId");

            b.ToTable("CartItems", (string?)null);
        });

        modelBuilder.Entity("CartApi.Infrastructure.CartRecord", b =>
        {
            b.Property<string>("UserId")
                .HasColumnType("TEXT");

            b.Property<DateTimeOffset?>("CheckoutCancelledAt")
                .HasColumnType("TEXT");

            b.Property<DateTimeOffset>("CreatedAt")
                .HasColumnType("TEXT");

            b.Property<DateTimeOffset?>("LastReminderAt")
                .HasColumnType("TEXT");

            b.Property<bool>("ReminderConsent")
                .HasColumnType("INTEGER");

            b.Property<int>("RemindersSent")
                .HasColumnType("INTEGER");

            b.Property<string>("Status")
                .IsRequired()
                .HasColumnType("TEXT");

            b.Property<DateTimeOffset>("UpdatedAt")
                .HasColumnType("TEXT");

            b.Property<long>("Version")
                .IsConcurrencyToken()
                .HasColumnType("INTEGER");

            b.HasKey("UserId");

            b.ToTable("Carts", (string?)null);
        });

        modelBuilder.Entity("CartApi.Infrastructure.CartItemRecord", b =>
        {
            b.HasOne("CartApi.Infrastructure.CartRecord", null)
                .WithMany("Items")
                .HasForeignKey("UserId")
                .OnDelete(DeleteBehavior.Cascade)
                .IsRequired();
        });

        modelBuilder.Entity("CartApi.Infrastructure.CartRecord", b =>
        {
            b.Navigation("Items");
        });
    }
}
