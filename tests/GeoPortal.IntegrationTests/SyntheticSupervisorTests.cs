using System.Text;
using GeoPortal.Application.Geospatial;
using GeoPortal.Infrastructure.Geospatial;

namespace GeoPortal.IntegrationTests;

public sealed partial class GeoPackageVerificationTests
{
    [Theory]
    [InlineData(false, SyntheticAttemptState.Verified)]
    [InlineData(true, SyntheticAttemptState.Failed)]
    public async Task SupervisorChecksFidelityAndLeavesOnlyProducerFile(bool change, SyntheticAttemptState expected)
    {
        var attempt = new SyntheticSupervisor();
        Assert.True(attempt.TryStart(attempt.Generation));
        using var input = new MemoryStream(Encoding.UTF8.GetBytes(change ? PointInput.Replace("[1,2]", "[1,3]") : PointInput));
        var result = await attempt.TryCompleteAsync(attempt.Generation, Issue(), input);
        Assert.Equal(expected, result!.State);
        Assert.Equal(change ? FixtureTransferOutcome.VerificationFailed : FixtureTransferOutcome.FidelityMatch, result.Outcome);
        Assert.Empty(Directory.EnumerateFileSystemEntries(Stage));
        Assert.Equal(Leaf, Assert.Single(Directory.EnumerateFiles(_workspace.FullName, "*", SearchOption.AllDirectories)));
    }

    [Fact]
    public async Task SupervisorRejectsAbandonedSlotAcrossFreshGenerations()
    {
        var first = new SyntheticSupervisor();
        var transfer = Issue(step =>
        {
            if (step == TransferStep.Cleaning)
                throw new IOException();
        });
        Assert.True(first.TryStart(first.Generation));
        Assert.Equal(SyntheticAttemptState.Quarantined, (await first.TryCompleteAsync(first.Generation, transfer))!.State);
        var retry = new SyntheticSupervisor();
        Assert.True(retry.TryStart(retry.Generation));
        Assert.Null(await retry.TryCompleteAsync(first.Generation, Issue()));
        var rejected = await retry.TryCompleteAsync(retry.Generation, Issue());
        Assert.Equal(SyntheticAttemptState.Quarantined, rejected!.State);
        Assert.Equal(FixtureTransferOutcome.StagingFailed, rejected.Outcome);
        Assert.True(File.Exists(Path.Combine(Stage, ".transfer-pending")));
    }
}
