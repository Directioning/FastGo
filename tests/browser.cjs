// Run only from windows-smoke.ps1 in a fresh, disposable directory.
const { chromium } = require('playwright');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const crypto = require('node:crypto');
const { setTimeout: wait } = require('node:timers/promises');

const channel = process.argv[2];
const ext = path.resolve('Extension');
const payload = crypto.randomBytes(2 * 1024 * 1024);
const hash = data => crypto.createHash('sha256').update(data).digest('hex');
const expected = hash(payload);
const name = channel + '.zip';
const server = require('node:http').createServer((req, res) => {
  if (!req.url.endsWith('.zip')) {
    res.setHeader('Content-Type', 'text/html');
    return res.end('<a href="/' + name + '">take</a><a href="/fallback.zip">fallback</a>');
  }
  res.writeHead(200, {
    'Content-Length': payload.length, 'Content-Type': 'application/zip',
    'Content-Disposition': 'attachment; filename="' + req.url.slice(1) + '"'
  });
  if (req.method === 'HEAD') return res.end();
  // Keep the download active while the extension checks the URL.
  let offset = 0;
  const timer = setInterval(() => {
    res.write(payload.subarray(offset, offset + 32768));
    offset += 32768;
    if (offset >= payload.length) res.end();
  }, 30);
  res.on('close', () => clearInterval(timer));
});

async function check(ctx) {
  const id = 'memmfgejnelbjifolhapmjggejbadcfp';
  if (channel === 'chrome') {
    const debug = await ctx.browser().newBrowserCDPSession();
    const loaded = await debug.send('Extensions.loadUnpacked', { path: ext });
    assert.equal(loaded.id, id);
  }
  const page = await ctx.newPage();
  page.setDefaultTimeout(12000);
  await page.goto('chrome-extension://' + id + '/popup.html');
  await page.check('#take');
  await page.waitForFunction(async () => (await chrome.storage.local.get('take')).take);
  const worker = ctx.serviceWorkers().find(w => w.url().includes(id)) ||
    await ctx.waitForEvent('serviceworker', { predicate: w => w.url().includes(id), timeout: 8000 });
  await page.goto('http://127.0.0.1:' + server.address().port);
  for (const action of ['take', 'fallback']) {
    const fallback = action === 'fallback';
    if (fallback) {
      fs.renameSync('inbox', 'saved-' + channel);
      fs.writeFileSync('inbox', 'test', { flag: 'wx' });
    }
    try {
      const pending = page.waitForEvent('download');
      await page.getByText(action, { exact: true }).click();
      const download = await pending;
      assert.equal(await download.failure(), fallback ? null : 'canceled');
      const receipts = await worker.evaluate(() => globalThis.receipts);
      assert.deepEqual(receipts.at(-1), fallback ? {ok:false, reason:'inbox_unavailable'} : {ok:true});
      let file;
      if (fallback) file = await download.path();
      else {
        for (let n = 0; n < 100; n++) {
          const matches = fs.readdirSync('files', {recursive:true}).filter(f => path.basename(f) === name);
          if (matches.length) {
            assert.equal(matches.length, 1);
            file = path.join('files', matches[0]);
            if (fs.statSync(file).size === payload.length && hash(fs.readFileSync(file)) === expected) break;
          }
          await wait(150);
        }
      }
      assert.ok(file, 'Missing download');
      assert.equal(hash(fs.readFileSync(file)), expected);
      console.log(channel, ctx.browser().version(), action, receipts.at(-1), expected);
    } finally {
      if (fallback) fs.unlinkSync('inbox');
    }
  }
}

async function main() {
  assert.ok(['chrome','msedge'].includes(channel));
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve));
  const ctx = await chromium.launchPersistentContext(path.resolve(channel), {
    channel, headless:true, acceptDownloads:true, ignoreDefaultArgs:['--disable-extensions'],
    args: channel === 'chrome' ? ['--enable-unsafe-extension-debugging','--no-first-run'] :
      ['--disable-extensions-except=' + ext, '--load-extension=' + ext, '--no-first-run']
  });
  let timeout;
  try {
    await Promise.race([check(ctx), new Promise((_, reject) => {
      timeout = setTimeout(() => reject(new Error('Timed out')), 60000);
    })]);
  } finally {
    clearTimeout(timeout);
    await ctx.close();
  }
}
main().catch(err => { console.error(err); process.exitCode = 1; }).finally(() => server.close());
