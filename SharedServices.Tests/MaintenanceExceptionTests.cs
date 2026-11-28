using Leosac.SharedServices;

namespace Leosac.SharedServices.Tests;

[TestClass]
public class MaintenanceExceptionTests
{
    [TestMethod]
    public void Constructors_PreserveMessageAndInnerException()
    {
        var empty = new MaintenanceException();
        var withMessage = new MaintenanceException("maintenance failed");
        var inner = new InvalidOperationException("inner");
        var withInner = new MaintenanceException("outer", inner);

        Assert.IsNotNull(empty);
        Assert.AreEqual("maintenance failed", withMessage.Message);
        Assert.AreEqual("outer", withInner.Message);
        Assert.AreSame(inner, withInner.InnerException);
    }
}
