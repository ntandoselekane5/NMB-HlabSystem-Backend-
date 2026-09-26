using NMB_HlabSystem_Backend_.Models;

namespace NMB.HlabSystem.Tests;

/// <summary>
/// Lab manager catalogue / stock rules.
/// Run with:  dotnet test
/// </summary>
public class LabManagerTests : IClassFixture<LabTestFixture>
{
    private readonly LabTestFixture _fx;

    public LabManagerTests(LabTestFixture fx) => _fx = fx;

    [Fact]
    public void Cannot_create_two_categories_with_the_same_name()
    {
        var mgr = _fx.ManagerService();
        Assert.Throws<InvalidOperationException>(() =>
            mgr.CreateCategory("Haematology", "duplicate"));
    }

    [Fact]
    public void Technician_must_be_assigned_at_least_one_test_type()
    {
        var mgr = _fx.ManagerService();
        Assert.Throws<InvalidOperationException>(() =>
            mgr.CreateLabTechnician(
                "Xola", "Dube", "9101015800082", "LT-999",
                "xola.dube@example.com", "0821111111",
                Array.Empty<int>()));
    }

    [Fact]
    public void Receiving_an_order_item_increases_stock_and_completes_the_order()
    {
        var mgr = _fx.ManagerService();
        var supplier = mgr.CreateSupplier("Bay Medical Supplies", "Anelisa Botha", "orders@baymed.co.za");
        var tube = mgr.CreateConsumable("EDTA Tube", reorderLevel: 10, quantityOnHand: 50, supplierId: supplier.Id);
        var before = tube.QuantityOnHand;

        var order = mgr.CreateOrder(supplier.Id, new[] { (tube.Id, 5) });
        Assert.Equal("Ordered", order.Status);
        Assert.True(_fx.Email.SentCount >= 1);

        var item = _fx.Db.OrderItems.Single(i => i.OrderId == order.Id);
        Assert.True(mgr.ReceiveOrderItem(order.Id, item.Id));

        Assert.Equal("Complete", mgr.GetOrder(order.Id)!.Status);
        Assert.Equal(before + 5, mgr.GetConsumable(tube.Id)!.QuantityOnHand);
    }
}
