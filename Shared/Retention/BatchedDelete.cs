namespace RelayFox.Api.Shared.Retention;

public static class BatchedDelete
{
    /// <summary>Runs <paramref name="deleteBatch"/> until it deletes fewer rows than <paramref name="batchSize"/>.</summary>
    public static async Task<int> RunAsync(int batchSize, Func<CancellationToken, Task<int>> deleteBatch, CancellationToken cancellationToken)
    {
        var total = 0;
        int deleted;
        do
        {
            deleted = await deleteBatch(cancellationToken);
            total += deleted;
        }
        while (deleted >= batchSize && !cancellationToken.IsCancellationRequested);

        return total;
    }
}
