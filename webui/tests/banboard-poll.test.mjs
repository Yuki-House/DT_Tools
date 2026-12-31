// 作用：用受控时钟与窗口可见性验证封神榜只读轮询；不连接 Steam。
import assert from 'node:assert/strict';
import test from 'node:test';
import { setImmediate as flush } from 'node:timers/promises';
import { observeBoard } from '../src/apps/banboard/observeBoard.js';

// Fake only the browser boundary. Reads remain unresolved until the test releases them.
function fixture(t) {
  const doc = new EventTarget();
  doc.hidden = false;
  const intervals = new Set(), reads = [], views = [];
  t.after(() => views.forEach(view => view.stop()));
  const globals = {
    document: doc,
    setInterval(fn, delay) { assert.equal(delay, 5000); intervals.add(fn); return fn; },
    clearInterval(fn) { intervals.delete(fn); },
    IntersectionObserver: class {
      constructor(cb) { this.cb = cb; }
      observe(root) { this.root = root; root.intersect = value => this.cb([{ isIntersecting: value }]); }
      disconnect() { this.root.intersect = () => {}; }
    },
  };
  for (const [name, value] of Object.entries(globals)) {
    const prior = Object.getOwnPropertyDescriptor(globalThis, name);
    Object.defineProperty(globalThis, name, { configurable: true, value });
    t.after(() => prior ? Object.defineProperty(globalThis, name, prior) : delete globalThis[name]);
  }
  function mount() {
    const root = { hasBox: true, getClientRects() { return this.hasBox ? [{}] : []; } };
    const values = [], busy = [];
    const view = observeBoard(root, () => new Promise(resolve => reads.push(resolve)),
      data => values.push(data), value => busy.push(value));
    function show(visible) { root.hasBox = visible; root.intersect(visible); }
    views.push(view);
    return { root, view, values, busy, show };
  }
  return {
    mount, reads, intervals,
    tick(n = 1) { while (n-- > 0) for (const fn of [...intervals]) fn(); },
    hideTab(value) { doc.hidden = value; doc.dispatchEvent(new Event('visibilitychange')); },
    async finish(index, value) { reads[index](value); await flush(); },
  };
}

test('hidden windows make zero requests for 60 s; tab and window both must be visible', async t => {
  const h = fixture(t), a = h.mount();
  a.show(false); h.tick(12);
  assert.equal(h.reads.length, 0);
  h.hideTab(true); a.show(true); h.tick(12);
  assert.equal(h.reads.length, 0);
  h.hideTab(false); h.hideTab(false);
  assert.equal(h.reads.length, 1);
  await h.finish(0, 'first');
  h.tick(1); await h.finish(1, 'tick');
  assert.deepEqual(a.values, ['first', 'tick']);
  a.show(false); h.tick(12);
  assert.equal(h.reads.length, 2);
  assert.equal(h.intervals.size, 0);
});

test('slow GET, minimize, restore, then tab-hide: no overlap or stale render', async t => {
  const h = fixture(t), a = h.mount();
  a.show(true); h.tick(12); assert.equal(h.reads.length, 1);
  a.show(false); a.show(true); h.tick(12); assert.equal(h.reads.length, 1);
  await h.finish(0, 'too old'); assert.deepEqual(a.values, []);
  assert.equal(h.reads.length, 2);
  h.hideTab(true); await h.finish(1, 'hidden'); assert.deepEqual(a.values, []);
  h.hideTab(false); await h.finish(2, 'restored'); assert.deepEqual(a.values, ['restored']);
});

test('POST completion coalesces follow-up GET; subsequent ticks do not extend the wait', async t => {
  const h = fixture(t), a = h.mount();
  a.show(true); a.view.refresh(); a.view.refresh(); h.tick(15);
  assert.equal(h.reads.length, 1);
  await h.finish(0, 'before POST');
  assert.deepEqual(a.values, []); assert.equal(h.reads.length, 2);
  h.tick(15); await h.finish(1, 'after POST');
  assert.deepEqual(a.values, ['after POST']); assert.equal(h.reads.length, 2);
});

test('unmount/reopen: old GET never races new window, visible peers share ticks', async t => {
  const h = fixture(t), a = h.mount();
  a.show(true); a.view.stop();
  const b = h.mount(), c = h.mount();
  b.show(true); c.show(true); h.tick(12);
  assert.equal(h.reads.length, 1);
  await h.finish(0, 'closed'); assert.equal(h.reads.length, 2);
  await h.finish(1, 'fresh'); h.tick();
  assert.equal(h.reads.length, 3);
  await h.finish(2, 'both');
  assert.deepEqual(a.values, []); assert.deepEqual(b.values, ['fresh', 'both']);
  assert.deepEqual(c.values, ['fresh', 'both']);
});

test('element hidden before observer notification: do not read or apply late data', async t => {
  const h = fixture(t), a = h.mount();
  a.show(true); a.root.hasBox = false;
  await h.finish(0, 'hidden'); h.tick(2);
  assert.deepEqual(a.values, []); assert.equal(h.reads.length, 1);
  a.show(false); a.show(true); await h.finish(1, 'visible');
  assert.deepEqual(a.values, ['visible']);
});
