namespace UsersOrders.UnitTests;

// Not one of the 5 unit tests: excluded from normal runs (dotnet test --filter "Category!=Demo").
// Run the GitHub workflow manually with "run_failing_demo" ticked: this test fails,
// the test job turns red and the build/deploy jobs are skipped.
public class PipelineDemoTests
{
    [Fact]
    [Trait("Category", "Demo")]
    public void IntentionallyFailingTest_BlocksDeploy()
    {
        Assert.Fail("Intentional failure: shows that CI blocks the deploy when a test fails");
    }
}
