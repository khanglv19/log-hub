using System.Threading.Channels;
using LogHub.Shared.Logs;
using Microsoft.Extensions.Options;

namespace LogHub.Ingestion.Application;

/// <summary>
/// Hàng đợi trong bộ nhớ giữa API nhận log và bộ ghi nền. Nhận cả lô hoặc từ chối cả lô
/// (không nhận một nửa), để ứng dụng gửi có thể gửi lại nguyên lô khi bị 429 mà không trùng log.
/// </summary>
public sealed class IngestionQueue
{
    private readonly Channel<LogDocument> _channel = Channel.CreateUnbounded<LogDocument>(
        new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });
    private readonly int _capacity;
    private readonly Lock _gate = new();
    private int _pending;

    public IngestionQueue(IOptions<IngestionOptions> options) => _capacity = options.Value.QueueCapacity;

    public int Pending => Volatile.Read(ref _pending);

    public int Capacity => _capacity;

    public bool TryEnqueue(IReadOnlyList<LogDocument> items)
    {
        lock (_gate)
        {
            if (_pending + items.Count > _capacity)
                return false;
            foreach (var item in items)
            {
                if (!_channel.Writer.TryWrite(item))
                    return false; // chỉ xảy ra khi đã Complete (đang tắt)
                _pending++;
            }
        }
        return true;
    }

    /// <summary>Đưa lại vào hàng đợi, bỏ qua giới hạn (dùng khi nạp lại lô ghi lỗi).</summary>
    internal void EnqueueUnbounded(IEnumerable<LogDocument> items)
    {
        lock (_gate)
        {
            foreach (var item in items)
            {
                if (_channel.Writer.TryWrite(item))
                    _pending++;
            }
        }
    }

    internal ChannelReader<LogDocument> Reader => _channel.Reader;

    internal void MarkDequeued(int count) => Interlocked.Add(ref _pending, -count);

    /// <summary>Không nhận thêm; bộ ghi nền ghi nốt phần còn lại rồi dừng.</summary>
    internal void Complete() => _channel.Writer.TryComplete();
}
