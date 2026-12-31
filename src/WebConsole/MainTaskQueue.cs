// 作用：承载需要回到 Unity 主线程执行的 HTTP 写操作任务，提供异步提交与轮询查询；不负责具体业务逻辑。
// 写操作仍在主线程按 FIFO 安全执行，但 HTTP 线程立即拿到 taskId，不再因主线程卡顿而 5 秒超时回包。
using System;
using System.Collections.Generic;
using DT_Tools.Commands;

namespace DT_Tools.WebConsole
{
    internal sealed class MainTask
    {
        public long Id;
        public Func<CommandResult> Work;

        private bool _done;
        private CommandResult _result;

        public bool Done { get { lock (this) return _done; } }

        public CommandResult Result { get { lock (this) return _result; } }

        public void Complete(CommandResult result)
        {
            lock (this)
            {
                if (_done) return;
                _done = true;
                _result = result ?? CommandResult.Fail("no result");
            }
        }
    }

    internal static class MainTaskQueue
    {
        private const int MaxHistory = 256;

        private static readonly object _lock = new object();
        private static readonly Queue<MainTask> _queue = new Queue<MainTask>();
        private static readonly Dictionary<long, MainTask> _tasks = new Dictionary<long, MainTask>();
        private static readonly Queue<long> _order = new Queue<long>();
        private static long _nextId;

        public static long Submit(Func<CommandResult> work)
        {
            if (work == null) throw new ArgumentNullException(nameof(work));

            var task = new MainTask { Work = work };
            lock (_lock)
            {
                long id = ++_nextId;
                task.Id = id;
                _queue.Enqueue(task);
                _tasks[id] = task;
                _order.Enqueue(id);
                TrimHistory();
                return id;
            }
        }

        public static bool TryGet(long id, out bool done, out CommandResult result)
        {
            lock (_lock)
            {
                if (!_tasks.TryGetValue(id, out var task))
                {
                    done = false;
                    result = null;
                    return false;
                }
                done = task.Done;
                result = task.Result;
                return true;
            }
        }

        // 由 WebConsole.Update() 在 Unity 主线程调用，按提交顺序执行。
        public static void Pump()
        {
            while (true)
            {
                MainTask task;
                lock (_lock)
                {
                    if (_queue.Count == 0) break;
                    task = _queue.Dequeue();
                }

                try
                {
                    DeferredCompletion.Begin(r => task.Complete(r));
                    CommandResult result = task.Work();
                    if (result == null || !result.IsDeferred)
                        task.Complete(result);
                }
                catch (Exception ex)
                {
                    Log.Exception("WebConsole", ex, $"主线程任务 {task.Id} 执行异常");
                    task.Complete(CommandResult.Fail("task error"));
                }
                finally
                {
                    DeferredCompletion.End();
                }
            }
        }

        // 仅回收已完成的历史任务，未完成的任务保留在队头，避免清理死循环。
        private static void TrimHistory()
        {
            while (_order.Count > MaxHistory)
            {
                long oldest = _order.Peek();
                if (!_tasks.TryGetValue(oldest, out var task) || !task.Done)
                    break;
                _order.Dequeue();
                _tasks.Remove(oldest);
            }
        }
    }
}
