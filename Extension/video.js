const b = document.createElement('button');
b.textContent = '↓ FastGo';
b.style.cssText = 'position:fixed;display:none;z-index:2147483647;background:#235ecf;color:white;border:none;border-radius:7px;padding:10px;cursor:pointer;font:14px sans-serif';
document.documentElement.append(b);

// 缓存 video 元素列表，DOM 变化时才刷新，避免每次 pointermove 全页查询。
let videos = [];
function refreshVideos() {
  videos = [...document.querySelectorAll('video')];
}
refreshVideos();
// DOM 频繁变化的页面上防抖刷新，避免观察器回调本身成为 CPU 热点。
let refreshTimer = 0;
new MutationObserver(() => {
  if (refreshTimer) return;
  refreshTimer = setTimeout(() => {
    refreshTimer = 0;
    refreshVideos();
  }, 300);
}).observe(document.documentElement, {
  childList: true,
  subtree: true
});

// pointermove 用 rAF 合并：一帧最多做一次命中检测，
// getBoundingClientRect 只对缓存列表逐个调用。
let pendingEvent = null;
let frameQueued = false;
function updateButton() {
  frameQueued = false;
  const e = pendingEvent;
  pendingEvent = null;
  if (!e || document.hidden) return;
  let rect = null;
  for (const v of videos) {
    if (!v.isConnected) continue;
    const r = v.getBoundingClientRect();
    if (e.clientX >= r.left && e.clientX <= r.right &&
        e.clientY >= r.top && e.clientY <= r.bottom) {
      rect = r;
      break;
    }
  }
  b.style.display = rect ? 'block' : 'none';
  if (rect) {
    b.style.left = Math.max(0, rect.right - 130) + 'px';
    b.style.top = Math.max(0, rect.top + 8) + 'px';
  }
}
document.addEventListener('pointermove', e => {
  if (e.target === b) return;
  pendingEvent = e;
  if (!frameQueued) {
    frameQueued = true;
    requestAnimationFrame(updateButton);
  }
}, true);

b.onclick = async e => {
  if (!e.isTrusted) return;
  e.preventDefault();
  e.stopPropagation();
  b.textContent = '发送中…';
  try {
    if (!await chrome.runtime.sendMessage({action: 'play'})) throw Error();
    b.textContent = '已提交 FastGo';
  } catch {
    b.textContent = '连接失败，请用扩展菜单';
  }
  setTimeout(() => b.textContent = '↓ FastGo', 2200);
};
