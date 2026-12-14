using System;
using System.Collections.Generic;
using SSMP.Game.Client.Entity;
using Xunit;

namespace SSMP.Tests;

public class DeferredParentResetsTests {
    [Fact]
    public void DeferOnDisable_prevents_flush_while_nested_and_drains_in_fifo_order() {
        var queue = new DeferredParentResetQueue();
        var log = new List<string>();

        using (queue.DeferOnDisable()) {
            using (queue.DeferOnDisable()) {
                queue.Enqueue(() => true, () => log.Add("first"));
                Assert.True(queue.IsDeferring);
                Assert.Equal(0, queue.Flush());
            }

            Assert.True(queue.IsDeferring);
            queue.Enqueue(() => true, () => log.Add("second"));
            Assert.Equal(0, queue.Flush());
        }

        Assert.False(queue.IsDeferring);
        Assert.Equal(2, queue.Flush());
        Assert.Equal(["first", "second"], log);
        Assert.Equal(0, queue.PendingCount);
    }

    [Fact]
    public void Flush_skips_entries_whose_guard_returns_false_and_continues_after_errors() {
        var queue = new DeferredParentResetQueue();
        var ran = new List<string>();
        var errors = new List<Exception>();

        queue.Enqueue(() => false, () => ran.Add("skipped"));
        queue.Enqueue(() => true, () => throw new InvalidOperationException("boom"));
        queue.Enqueue(() => true, () => ran.Add("after"));

        var count = queue.Flush(errors.Add);

        Assert.Equal(1, count);
        Assert.Equal(["after"], ran);
        Assert.Single(errors);
        Assert.Equal("boom", errors[0].Message);
    }

    [Fact]
    public void Flush_drains_cascading_enqueues_within_single_call() {
        var queue = new DeferredParentResetQueue();
        var log = new List<string>();

        queue.Enqueue(
            () => true,
            () => {
                log.Add("outer");
                queue.Enqueue(() => true, () => log.Add("inner"));
            });

        Assert.Equal(2, queue.Flush());
        Assert.Equal(["outer", "inner"], log);
    }
}
