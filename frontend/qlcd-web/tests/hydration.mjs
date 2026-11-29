import assert from 'node:assert/strict';
import { spawn } from 'node:child_process';
import { createServer } from 'node:net';
import { chromium } from 'playwright-core';

// Fresh temporary Chrome profile, no extensions; API is mocked, never SQL.
let server, browser;
let baseURL = process.env.QLCD_HYDRATION_URL;
const externalControl = process.argv.includes('--external-control');
try {
  if (!baseURL) {
    const socket = createServer();
    await new Promise(done => socket.listen(0, '127.0.0.1', done));
    const port = socket.address().port;
    await new Promise(done => socket.close(done));
    baseURL = `http://127.0.0.1:${port}`;
    server = spawn(process.execPath, ['node_modules/next/dist/bin/next', 'start', '-H', '127.0.0.1', '-p', String(port)], { stdio: 'pipe' });
    let log = '';
    server.stdout.on('data', chunk => { log += chunk; });
    server.stderr.on('data', chunk => { log += chunk; });
    for (let n = 0; !log.includes('Ready in'); n++) {
      assert.ok(n < 200 && server.exitCode === null, `Next failed: ${log}`);
      await new Promise(done => setTimeout(done, 100));
    }
  }
  browser = await chromium.launch({ executablePath: process.env.QLCD_CHROMIUM_PATH, args: ['--disable-extensions'] });
  for (const inject of externalControl ? [false, true] : [false]) {
    const context = await browser.newContext({ baseURL });
    const page = await context.newPage();
    const hydrationErrors = [], pageErrors = [];
    page.on('console', message => {
      if (/hydrat|server rendered|server-rendered/i.test(message.text())) hydrationErrors.push(message.text());
    });
    page.on('pageerror', error => pageErrors.push(error.message));
    await page.route('**/api/v1/**', route => {
      assert.equal(route.request().method(), 'GET', 'No business writes allowed');
      return route.fulfill({ status: 401, json: { message: 'Synthetic anonymous session' } });
    });
    if (inject) await context.addInitScript(() => {
      // Test-only stand-in for a content script, before React runs.
      const addClass = () => {
        if (!document.documentElement) return;
        document.documentElement.classList.add('mdl-js');
        observer.disconnect();
      };
      const observer = new MutationObserver(addClass);
      observer.observe(document, { childList: true });
      addClass();
    });
    const response = await page.goto('/login');
    const html = await response.text();
    const ssrClass = html.match(/<html\b[^>]*\bclass="([^"]*)"/)?.[1];
    assert.ok(ssrClass, 'SSR html must retain layout classes');
    assert.ok(!ssrClass.split(/\s+/).includes('mdl-js'));
    // An effect fetch and a working React interaction prove hydration completed.
    await page.getByRole('button', { name: /Thiết lập Authenticator/ }).click();
    await page.getByLabel('Mã kích hoạt', { exact: true }).waitFor();
    await page.waitForLoadState('networkidle');
    const clientClass = await page.locator('html').getAttribute('class');
    assert.equal(clientClass, inject ? `${ssrClass} mdl-js` : ssrClass);
    assert.equal(await page.locator('html').getAttribute('lang'), 'vi');
    if (inject) assert.ok(hydrationErrors.length > 0, 'Use a development server for the external-mutation diagnostic');
    else assert.deepEqual(hydrationErrors, [], 'Clean browser hydration warnings');
    assert.deepEqual(pageErrors, []);
    console.log(JSON.stringify({ mode: inject ? 'external-script-control' : 'clean', ssrClass, clientClass, hydrationWarnings: hydrationErrors.length, pageErrors: pageErrors.length }));
    await context.close();
  }
} finally {
  await browser?.close();
  server?.kill('SIGTERM');
}
