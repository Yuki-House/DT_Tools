
// 主线程写操作以异步任务提交：POST 立即返回 pending + taskId，
// 这里持续轮询直到任务真正完成，避免主线程长帧导致的 5s 超时回包与延迟写错位。
async function pollTask(taskId) {
  const maxWait = 400; // 400 × 120ms ≈ 48s，防止主线程长期停摆时无限挂起
  for (let i = 0; i < maxWait; i++) {
    await new Promise(resolve => setTimeout(resolve, 120));
    const j = await request('/api/task?id=' + encodeURIComponent(taskId));
    if (j.unauthorized || j.offline) return j;
    if (!j.ok) return j;
    if (j.done) return j.result || { ok: true };
  }
  return { ok: false, error: 'task timeout' };
}

async function request(path, opts = {}) {
  const headers = { ...(opts.headers || {}), 'X-DT-Async-Tasks': '1' };
  let res;
  try {
    res = await fetch(path, { ...opts, headers });
  } catch {
    return { ok: false, error: 'network error', offline: true };
  }
  if (res.status === 401) {
    location.href = '/login.html';
    return { ok: false, error: 'unauthorized', unauthorized: true };
  }
  const text = await res.text();
  try {
    const data = JSON.parse(text);
    // 兼容两种异步提交响应：{ok:true,pending:true,taskId} 与 {ok:true,data:{pending:true,taskId}}
    const pending = data && data.pending === true
      ? data
      : (data && data.data && data.data.pending === true ? data.data : null);
    if (pending && pending.taskId != null)
      return await pollTask(pending.taskId);
    return data;
  } catch {
    return { ok: res.ok, error: text || 'HTTP ' + res.status };
  }
}

function post(path, body) {
  return request(path, {
    method: 'POST',
    headers: body === undefined ? undefined : { 'Content-Type': 'application/json' },
    body: body === undefined ? undefined : JSON.stringify(body),
  });
}

export const API = {
  run: (cmd, sessionId) => request('/api/run', {
    method: 'POST',
    headers: sessionId ? { 'X-DT-Session': sessionId } : undefined,
    body: cmd,
  }),
  logSince: (seq) => request('/api/log?since=' + seq),
  meta: () => request('/api/meta'),
  wsLogUrl: (wsPort) =>
    (location.protocol === 'https:' ? 'wss://' : 'ws://')
    + (wsPort ? location.hostname + ':' + wsPort : location.host)
    + '/api/log/ws',
  commands: () => request('/api/commands'),
  steamPlayers: () => request('/api/steam/players'),
  steamNews: (lang) => request('/api/steam/news?lang=' + encodeURIComponent(lang)),

  updateStatus: () => request('/api/update/status'),
  updateCheck: () => post('/api/update/check'),
  updateDownload: () => post('/api/update/download'),
  updateReveal: () => post('/api/update/reveal'),

  mcpStatus: () => request('/api/mcp/status'),
  mcpToggle: (enabled) => post('/api/mcp/toggle', { enabled }),

  fsList: (path) => request('/api/fs/list' + (path ? '?path=' + encodeURIComponent(path) : '')),

  gameExit: () => post('/api/game/exit'),

  configList: () => request('/api/config/list'),
  configTags: () => request('/api/config/tags'),
  configUpdate: (section, key, value) => post('/api/config/update', { section, key, value }),
  configSave: () => post('/api/config/save'),
  configReset: (section) => post('/api/config/reset', section ? { section } : {}),
  configImport: (format, mode, content) => post('/api/config/import', { format, mode, content }),
  exportCfgUrl: '/api/config/export.cfg',

  sectionLog: (section) => request('/api/config/section/' + encodeURIComponent(section) + '/log'),
  sectionLogClear: (section) => post('/api/config/section/' + encodeURIComponent(section) + '/log/clear'),

  matchStats: (query) => request('/api/matchstats/state' + (query ? '?query=' + encodeURIComponent(query) : '')),
  matchStatsClear: () => post('/api/matchstats/clear'),
  matchStatsRemove: (steamId) => post('/api/matchstats/remove', { steamId }),

  banBoard: () => request('/api/banboard/state'),
  banBoardRefresh: () => post('/api/banboard/refresh'),

  automationStatus: () => request('/api/automation/status'),
  automationHost: (enabled) => post('/api/automation/host', { enabled }),
  moduleLog: (id) => request('/api/automation/modules/' + encodeURIComponent(id) + '/log'),
  moduleLogClear: (id) => post('/api/automation/modules/' + encodeURIComponent(id) + '/log/clear'),

  dummyState: () => request('/api/dummy/state'),
  dummyCharacters: () => request('/api/dummy/characters'),
  dummyCreate: (name, characterId) => post('/api/dummy/create', { name, characterId }),
  dummyRemove: (name) => post('/api/dummy/remove', { name }),
  dummyRemoveAll: () => post('/api/dummy/remove-all'),
  dummyReady: (name, ready) => post('/api/dummy/ready', { name, ready }),
  dummyPick: (name, characterId) => post('/api/dummy/pick', { name, characterId }),

  mp3State: () => request('/api/mp3/state'),
  mp3Play: (path, listId) => post('/api/mp3/play', { path, listId }),
  mp3Index: (index, listId) => post('/api/mp3/index', { index, listId }),
  mp3Next: (delta = 1) => post('/api/mp3/next', { delta }),
  mp3Pause: () => post('/api/mp3/pause'),
  mp3Resume: () => post('/api/mp3/resume'),
  mp3Stop: () => post('/api/mp3/stop'),
  mp3Seek: (position) => post('/api/mp3/seek', { position }),
  mp3Volume: (volume) => post('/api/mp3/volume', { volume }),
  mp3Mic: (enabled) => post('/api/mp3/mic', { enabled }),
  mp3Local: (enabled) => post('/api/mp3/local', { enabled }),
  mp3Mode: (mode) => post('/api/mp3/mode', { mode }),
  mp3PlaylistAdd: (path, listId, extra = {}) => post('/api/mp3/playlist/add', { path, listId, ...extra }),
  mp3PlaylistAlias: (index, alias, listId) => post('/api/mp3/playlist/alias', { index, alias, listId }),
  mp3PlaylistUpdate: (index, listId, fields = {}) => post('/api/mp3/playlist/update', { index, listId, ...fields }),
  mp3NeteaseInfo: (input, ipMode, fallbackIp) => post('/api/mp3/netease/info', { input, ipMode, fallbackIp }),
  mp3NeteaseSettings: () => request('/api/mp3/netease/settings'),
  mp3NeteaseSettingsSet: (settings) => post('/api/mp3/netease/settings', settings),
  mp3PlaylistRemove: (index, listId) => post('/api/mp3/playlist/remove', { index, listId }),
  mp3PlaylistMove: (from, to, listId) => post('/api/mp3/playlist/move', { from, to, listId }),
  mp3PlaylistClear: (listId) => post('/api/mp3/playlist/clear', { listId }),
  mp3ListSelect: (id) => post('/api/mp3/lists/select', { id }),
  mp3ListCreate: (name) => post('/api/mp3/lists/create', { name }),
  mp3ListRename: (id, name) => post('/api/mp3/lists/rename', { id, name }),
  mp3ListDelete: (id) => post('/api/mp3/lists/delete', { id }),
  gamepadState: () => request('/api/gamepad/state'),
  gamepadBind: (layer, button, output) => post('/api/gamepad/bind', { layer, button, output }),
  gamepadToggle: (button) => post('/api/gamepad/toggle', { button }),
  gamepadReset: () => post('/api/gamepad/reset'),
  tabletState: (since) => request('/api/tablet/state?since=' + since),
  tabletSend: (text) => post('/api/tablet/send', { text }),
  tabletPhoto: (data) => post('/api/tablet/photo', { data }),
  tabletPhotoUrl: (key) => '/api/tablet/photo?key=' + key,
  tabletClear: (scope) => post('/api/tablet/clear', { scope }),
  tabletPhotoBlob: async (key) => {
    const res = await fetch('/api/tablet/photo?key=' + key);
    if (!res.ok) throw new Error('照片读取失败');
    return res.blob();
  },
};

export function createPoller(fn, ms) {
  let timer = null;
  const tick = () => { if (!document.hidden) fn(); };
  const onVisible = () => { if (!document.hidden && timer) fn(); };
  return {
    start() {
      if (timer) return;
      document.addEventListener('visibilitychange', onVisible);
      tick();
      timer = setInterval(tick, ms);
    },
    stop() {
      if (!timer) return;
      document.removeEventListener('visibilitychange', onVisible);
      clearInterval(timer);
      timer = null;
    },
  };
}
