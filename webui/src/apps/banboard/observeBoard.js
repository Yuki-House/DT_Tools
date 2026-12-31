// 作用：管理封神榜实例的可见性、读取去重与响应代次；不处理业务数据或修改接口。
let pendingStateRead = null;
let sequence = 0;

function stateRead(read) {
  if (!pendingStateRead) {
    const promise = read().catch(() => ({ ok: false })).finally(() => { pendingStateRead = null; });
    pendingStateRead = { sequence: ++sequence, promise };
  }
  return pendingStateRead;
}

export function observeBoard(root, read, render, setLoading) {
  let timer = null;
  let intersecting = false;
  let disposed = false;
  let epoch = 0;
  let subscribed = false;
  let requiredSequence = 0;

  const shown = () => !disposed && intersecting && !document.hidden && root.getClientRects().length > 0;
  const generation = () => timer !== null && shown() ? epoch : null;

  async function refresh(requireFresh = true) {
    const stamp = generation();
    if (stamp === null) return;
    // 恢复可见或手动刷新完成后，须读取事件发生之后的状态。
    if (requireFresh) requiredSequence = sequence + 1;
    if (subscribed) return;
    subscribed = true;
    setLoading(true);
    const job = stateRead(read);
    const data = await job.promise;
    if (stamp !== epoch) return;
    subscribed = false;
    if (stamp !== generation()) return;
    if (job.sequence < requiredSequence) return refresh(false);
    render(data);
    setLoading(false);
  }

  function sync() {
    const visible = shown();
    if (visible === (timer !== null)) return;
    ++epoch;
    if (visible) {
      timer = setInterval(() => refresh(false), 5000);
      refresh();
    } else {
      clearInterval(timer);
      timer = null;
      subscribed = false;
      setLoading(false);
    }
  }

  const observer = new IntersectionObserver(entries => {
    for (const entry of entries) {
      intersecting = entry.isIntersecting;
      sync();
    }
  });
  observer.observe(root);
  document.addEventListener('visibilitychange', sync);

  return {
    refresh, generation,
    stop() {
      disposed = true;
      sync();
      observer.disconnect();
      document.removeEventListener('visibilitychange', sync);
    },
  };
}
