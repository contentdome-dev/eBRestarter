using Shouldly;
using eBRestarter.Presentation.BehavioralComponents.Services;

namespace eBRestarter.XUnit.Test.MutationTests.Presentation.Services;

[Trait("Category", "Mutation")]
public sealed class DialogQueueServiceMutationTests
{
    private static readonly TimeSpan WaitTimeout = TimeSpan.FromSeconds(5);

    private readonly DialogQueueService _sut = new();

    [Fact]
    public async Task ShowWhenPossibleAsync_ShouldReturnTheResultOfTheDialog()
    {
        int result = await _sut.ShowWhenPossibleAsync(() => Task.FromResult(42));

        result.ShouldBe(42);
    }

    [Fact]
    public async Task ShowWhenPossibleAsync_ShouldShowTheNextDialog_OnlyAfterTheOpenOneIsClosed()
    {
        FakeDialog firstDialog = new();
        FakeDialog secondDialog = new();

        Task<int> first = _sut.ShowWhenPossibleAsync(firstDialog.ShowAsync);
        Task<int> second = _sut.ShowWhenPossibleAsync(secondDialog.ShowAsync);

        firstDialog.WasShown.ShouldBeTrue();
        secondDialog.WasShown.ShouldBeFalse();

        firstDialog.Close(1);
        (await first.WaitAsync(WaitTimeout)).ShouldBe(1);
        await secondDialog.Shown.WaitAsync(WaitTimeout);

        secondDialog.Close(2);
        (await second.WaitAsync(WaitTimeout)).ShouldBe(2);
    }

    [Fact]
    public async Task ShowWhenPossibleAsync_ShouldShowWaitingDialogsInTheOrderTheyWereRequested()
    {
        FakeDialog[] dialogs = Enumerable.Range(0, 3).Select(_ => new FakeDialog()).ToArray();
        List<int> order = new();

        Task<int>[] results = dialogs
            .Select((dialog, index) => _sut.ShowWhenPossibleAsync(() =>
            {
                lock (order)
                {
                    order.Add(index);
                }

                return dialog.ShowAsync();
            }))
            .ToArray();

        for (int index = 0; index < dialogs.Length; index++)
        {
            await dialogs[index].Shown.WaitAsync(WaitTimeout);
            dialogs[index].Close(index);
            (await results[index].WaitAsync(WaitTimeout)).ShouldBe(index);
        }

        order.ShouldBe(new[] { 0, 1, 2 });
    }

    [Fact]
    public async Task ShowWhenPossibleAsync_ShouldLetTheNextDialogOpen_WhenADialogFails()
    {
        InvalidOperationException failure = new("Dialog failed");

        InvalidOperationException thrown = await Should.ThrowAsync<InvalidOperationException>(() => _sut.ShowWhenPossibleAsync<int>(() => Task.FromException<int>(failure)));

        thrown.ShouldBeSameAs(failure);
        (await _sut.ShowWhenPossibleAsync(() => Task.FromResult(7)).WaitAsync(WaitTimeout)).ShouldBe(7);
    }

    [Fact]
    public async Task ShowWhenPossibleAsync_ShouldLetTheNextDialogOpen_WhenShowingADialogThrows()
    {
        await Should.ThrowAsync<InvalidOperationException>(() => _sut.ShowWhenPossibleAsync<int>(() => throw new InvalidOperationException("No window")));

        (await _sut.ShowWhenPossibleAsync(() => Task.FromResult(7)).WaitAsync(WaitTimeout)).ShouldBe(7);
    }

    [Fact]
    public async Task ShowWhenPossibleAsync_ShouldRejectAMissingDialog()
    {
        await Should.ThrowAsync<ArgumentNullException>(() => _sut.ShowWhenPossibleAsync<int>(null!));

        (await _sut.ShowWhenPossibleAsync(() => Task.FromResult(7)).WaitAsync(WaitTimeout)).ShouldBe(7);
    }

    private sealed class FakeDialog
    {
        private readonly TaskCompletionSource<int> _closed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _shown = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public bool WasShown => _shown.Task.IsCompleted;

        public Task Shown => _shown.Task;

        public Task<int> ShowAsync()
        {
            _shown.SetResult();
            return _closed.Task;
        }

        public void Close(int result)
        {
            _closed.SetResult(result);
        }
    }
}
