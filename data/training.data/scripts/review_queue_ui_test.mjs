// Dependency-free controller smoke tests. Run: node --test review_queue_ui_test.mjs
// The small DOM shim exercises events/state, not browser layout or image decoding.
import { readFile } from 'node:fs/promises';
import { test } from 'node:test';
import assert from 'node:assert/strict';
import vm from 'node:vm';

const html = await readFile(new URL('./review_queue.html', import.meta.url), 'utf8');
const source = html.match(/<script>\s*([\s\S]*?)<\/script>/)[1];

function bundle(overrides = {}) {
  return {
    schema: 'lt-review-bundle-v1', bundleId: 'abc123', seed: 'test', armSeconds: 10,
    pages: [{
      id: 'witness/1', witness: 'witness', page: '1', leaf: '1', split: 'test',
      image: { path: '/scan.png', href: 'images/scan.png', sha256: 'a'.repeat(64) },
      ocr: { path: '/scan.json', sha256: 'b'.repeat(64) }, width: 1000, height: 2000
    }],
    tasks: ['line', 'gap', 'empty-page'].map((kind, i) => ({
      id: `000${i}`, pageId: 'witness/1', kind, bbox: [10, 20, 500, 100],
      contextBbox: [0, 0, 1000, 200], lineIndex: kind === 'line' ? 0 : null,
      text: kind === 'line' ? 'Ἐν ἀρχῇ' : '', confidence: 0.4, confidenceCount: 1,
      neighbors: [{ bbox: [0, 0, 20, 20], text: 'γειτονικό', lineIndex: 1 }], gapRatio: null
    })),
    arms: {
      A: { strategy: 'priority', taskIds: ['0000', '0001', '0002'], leafIds: ['witness/1'] },
      B: { strategy: 'random', taskIds: ['0002', '0000', '0001'], leafIds: ['witness/1'] }
    },
    ...overrides
  };
}

function harness(data = bundle(), { storage = new Map(), unavailable = false } = {}) {
  let now = 0, serial = 0;
  const intervals = [], images = [], blobs = [], downloads = [], drawCalls = [];
  class Element {
    constructor(id) {
      this.id = id; this.value = ''; this.textContent = ''; this.hidden = false;
      this.disabled = false; this.checked = false; this.style = {}; this.clientWidth = 1002;
      this.listeners = new Map();
    }
    addEventListener(type, fn) {
      if (!this.listeners.has(type)) this.listeners.set(type, []);
      this.listeners.get(type).push(fn);
    }
    fire(type) {
      for (const fn of this.listeners.get(type) ?? []) fn({ preventDefault() {} });
    }
    click() { if (!this.disabled) this.fire('click'); }
    focus() {}
    remove() {}
    getContext() {
      return {
        drawImage: (...args) => drawCalls.push(args), save() {}, scale() {},
        strokeRect() {}, restore() {}
      };
    }
  }
  const elements = Object.fromEntries([...html.matchAll(/\bid="([^"]+)"/g)].map(match => [match[1], new Element(match[1])]));
  elements.reviewBundle.textContent = JSON.stringify(data);
  elements.arm.value = 'A';
  elements.zoom.value = 'fit';
  elements.recoveredRows.value = '0';
  for (const match of html.matchAll(/<[^>]*\bid="([^"]+)"[^>]*>/g)) {
    if (/\bhidden(?:\s|>)/.test(match[0])) elements[match[1]].hidden = true;
    if (/\bdisabled(?:\s|>)/.test(match[0])) elements[match[1]].disabled = true;
  }
  const document = new Element('document');
  document.getElementById = id => elements[id];
  document.hidden = false;
  document.body = { append() {} };
  document.createElement = () => {
    const link = new Element('download');
    link.click = () => downloads.push({ filename: link.download, href: link.href });
    return link;
  };
  const window = new Element('window');
  const localStorage = {
    getItem(key) {
      if (unavailable) throw new Error('Storage disabled');
      return storage.get(key) ?? null;
    },
    setItem(key, value) {
      if (unavailable) throw new Error('Storage disabled');
      storage.set(key, value);
    }
  };
  class TestURL extends URL {
    static createObjectURL(blob) { blobs.push(blob); return `blob:test-${blobs.length}`; }
    static revokeObjectURL() {}
  }
  class Image {
    naturalWidth = 1000;
    naturalHeight = 2000;
    set src(value) { this.href = value; images.push(this); }
  }
  const context = vm.createContext({
    document, window, localStorage, Image, URL: TestURL, Blob, console,
    performance: { now: () => now },
    crypto: { randomUUID: () => `00000000-0000-4000-8000-${String(++serial).padStart(12, '0')}` },
    setInterval: fn => intervals.push(fn), setTimeout() {}
  });
  vm.runInContext(source, context, { filename: 'review_queue.html' });
  const $ = id => elements[id];
  const set = (id, value) => { $(id).value = value; $(id).fire('input'); };
  const check = (id, value = true) => { $(id).checked = value; $(id).fire('input'); };
  const key = (reviewer = 'Ada', arm = 'A') => `lt-review:v1:${data.bundleId}:${encodeURIComponent(reviewer)}:${arm}`;
  return {
    $, set, check, storage, document, window, images, downloads, blobs, drawCalls,
    open(reviewer = 'Ada', arm = 'A') {
      $('reviewer').value = reviewer; $('arm').value = arm; $('openSession').click();
    },
    load() { assert.ok(images.length); images.at(-1).onload(); },
    start() { $('startPause').click(); },
    submit() { $('judgmentForm').fire('submit'); },
    correct() { set('decision', 'correct'); check('verified'); },
    elapse(ms, tick = true) { now += ms; if (tick) intervals.forEach(fn => fn()); },
    saved(reviewer = 'Ada', arm = 'A') { return JSON.parse(storage.get(key(reviewer, arm))); },
    async export() { $('exportSession').click(); return JSON.parse(await blobs.at(-1).text()); },
    key
  };
}

test('template is self-contained and handles OCR as text, not HTML', () => {
  assert.ok(html.includes('__BUNDLE_JSON__'));
  assert.doesNotMatch(source, /\.innerHTML\b|\beval\(/);
  assert.doesNotMatch(html, /<script[^>]+\bsrc=|<link[^>]+\bhref=/i);
  const data = bundle();
  data.tasks[0].text = '</textarea><script>alert("x")</script> Ἑλληνικά';
  const h = harness(data);
  h.open(); h.load();
  assert.equal(h.$('originalText').value, data.tasks[0].text);
  assert.equal(h.$('correctedText').value, data.tasks[0].text);
  assert.doesNotMatch(h.$('taskMetadata').textContent, /priority|random|confidence/i);
  assert.equal(h.$('saveJudgment').textContent.includes('priority'), false);
});

test('reviewer required; pause/resume, navigation, and partial work count exactly once', async () => {
  const h = harness();
  h.open('');
  assert.match(h.$('sessionMessage').textContent, /required/);
  h.open(); h.load(); h.start();
  h.elapse(1200, false);
  h.start(); // Pause checkpoints even without a timer tick.
  assert.equal(h.saved().elapsedMs, 1200);
  h.submit();
  assert.equal(h.saved().judgments.length, 0);
  h.elapse(10000);
  h.start(); h.elapse(800);
  h.correct(); h.submit();
  assert.equal(h.saved().judgments[0].seconds, 2);
  h.elapse(300); // Next scan is still loading; navigation time counts.
  h.load();
  h.set('decision', 'corrected');
  h.set('correctedText', 'πρῶτος\nδεύτερος');
  h.check('verified'); h.set('recoveredRows', '2');
  h.elapse(700); h.submit();
  h.load(); h.elapse(1500, false);
  const result = await h.export();
  assert.equal(result.schema, 'lt-review-session-v1');
  assert.equal(result.elapsedSeconds, 4.5);
  assert.deepEqual(result.judgments.map(j => j.seconds), [2, 1]);
  assert.equal(h.saved().itemMs, 1500);
  assert.equal(h.$('sessionStatus').textContent, 'Paused');
  h.elapse(50000);
  assert.equal((await h.export()).elapsedSeconds, 4.5);
});

test('time limit caps active time, saves pending work time, and blocks late judgments', async () => {
  const h = harness(bundle({ armSeconds: 2 }));
  h.open(); h.load(); h.start(); h.correct();
  h.elapse(2500, false); h.submit();
  assert.equal(h.saved().elapsedMs, 2000);
  assert.equal(h.saved().itemMs, 2000);
  assert.equal(h.saved().judgments.length, 0);
  assert.equal(h.$('startPause').disabled, true);
  assert.equal(h.$('judgmentFields').disabled, true);
  h.elapse(10000);
  const result = await h.export();
  assert.equal(result.elapsedSeconds, 2);
  assert.equal(result.judgments.length, 0);
});

test('hidden tab and page exit pause; reload restores time, judgments, and draft', () => {
  const h = harness();
  h.open(); h.load(); h.start(); h.correct(); h.elapse(500); h.submit(); h.load();
  h.set('decision', 'corrected'); h.set('correctedText', 'νέα γραμμή'); h.set('recoveredRows', '1');
  h.elapse(300, false);
  h.document.hidden = true; h.document.fire('visibilitychange');
  assert.equal(h.saved().elapsedMs, 800);
  h.elapse(20000);
  h.document.hidden = false; h.document.fire('visibilitychange');
  assert.equal(h.$('sessionStatus').textContent, 'Paused');
  const restored = harness(bundle(), { storage: h.storage });
  restored.load();
  assert.equal(restored.$('sessionStatus').textContent, 'Paused');
  assert.equal(restored.$('correctedText').value, 'νέα γραμμή');
  assert.equal(restored.$('recoveredRows').value, '1');
  restored.start(); restored.elapse(200, false);
  restored.window.fire('pagehide');
  assert.equal(restored.saved().elapsedMs, 1000);
  assert.equal(restored.saved().itemMs, 500);
  restored.window.fire('beforeunload');
  assert.equal(restored.saved().elapsedMs, 1000);
});

test('switching reviewer or arm does not reset existing session budgets', () => {
  const h = harness();
  h.open(); h.load(); h.start(); h.elapse(2300); h.start();
  const sessionId = h.saved().sessionId;
  h.open('Ada', 'B'); h.load(); h.start(); h.elapse(700); h.start();
  h.open('Other', 'A'); h.load();
  assert.equal(h.saved('Other').elapsedMs, 0);
  h.open('Ada', 'A'); h.load();
  assert.equal(h.saved().elapsedMs, 2300);
  assert.equal(h.saved().sessionId, sessionId);
  assert.equal(h.saved('Ada', 'B').elapsedMs, 700);
});

test('window focus loss pauses once and requires an explicit resume', () => {
  const h = harness();
  h.open(); h.load(); h.start(); h.elapse(350, false);
  h.window.fire('blur');
  assert.equal(h.saved().elapsedMs, 350);
  assert.equal(h.$('sessionStatus').textContent, 'Paused');
  h.elapse(15000);
  h.window.fire('blur');
  assert.equal(h.saved().elapsedMs, 350);
  h.start(); h.elapse(150); h.start();
  assert.equal(h.saved().elapsedMs, 500);
});

test('verification, unchanged originals, corrected lines and recovered row counts are validated', () => {
  const h = harness();
  h.open(); h.load(); h.start();
  h.set('decision', 'correct'); h.submit();
  assert.match(h.$('judgmentError').textContent, /Verify/);
  h.check('verified'); h.set('correctedText', 'changed'); h.submit();
  assert.match(h.$('judgmentError').textContent, /Only Corrected/);
  h.set('decision', 'corrected'); h.set('correctedText', 'Ἐν ἀρχῇ'); h.submit();
  assert.match(h.$('judgmentError').textContent, /must differ/);
  h.set('correctedText', 'ἐν ἀρχῇ'); h.elapse(10); h.submit(); h.load();
  h.set('decision', 'corrected'); h.check('verified'); h.set('correctedText', 'one\n\n two');
  for (const rows of ['', '0', '-1', '1', '1.5', '3']) {
    h.set('recoveredRows', rows); h.submit();
    assert.equal(h.saved().judgments.length, 1, rows);
    assert.equal(h.$('judgmentError').hidden, false, rows);
  }
  h.set('recoveredRows', '2'); h.elapse(10); h.submit(); h.load();
  h.set('decision', 'not-target');
  h.set('correctedText', 'not a correction');
  h.elapse(10); h.submit();
  const saved = h.saved();
  assert.equal(saved.judgments.length, 3);
  assert.equal(saved.judgments[2].correctedText, '');
  assert.equal(saved.judgments[2].recoveredRows, 0);
  assert.equal(saved.judgments[2].verified, false);
  assert.equal(h.$('sessionStatus').textContent, 'Queue complete');
  assert.equal(saved.itemMs, 0);
});

test('missing scans block judgments and pause without losing loading time', async () => {
  const h = harness();
  h.open();
  assert.equal(h.$('startPause').disabled, true);
  h.load(); h.start(); h.correct(); h.elapse(600); h.submit();
  h.elapse(400, false); h.images.at(-1).onerror();
  assert.equal(h.$('sessionStatus').textContent, 'Paused');
  assert.equal(h.$('startPause').disabled, true);
  assert.equal(h.$('judgmentFields').disabled, true);
  assert.equal((await h.export()).elapsedSeconds, 1);
  h.$('retryImage').click(); h.load();
  assert.equal(h.$('startPause').disabled, false);
});

test('unavailable browser storage retains sessions in memory and warns to export', async () => {
  const h = harness(bundle(), { unavailable: true });
  h.open(); h.load(); h.start(); h.elapse(1400); h.start();
  assert.equal(h.$('storageWarning').hidden, false);
  h.open('Ada', 'B'); h.load();
  h.open('Ada', 'A'); h.load();
  assert.equal((await h.export()).elapsedSeconds, 1.4);
});

test('invalid saved data is not overwritten; another-tab writes stop this tab', async () => {
  const storage = new Map([['lt-review:v1:abc123:Ada:A', '{broken']]);
  const h = harness(bundle(), { storage });
  h.open();
  assert.equal(storage.get(h.key()), '{broken');
  assert.match(h.$('sessionMessage').textContent, /not been overwritten/);
  const other = harness();
  other.open(); other.load(); other.start(); other.elapse(500); other.start();
  const external = other.saved();
  external.sessionId = 'other-tab';
  other.storage.set(other.key(), JSON.stringify(external));
  other.start();
  assert.equal(other.$('sessionStatus').textContent, 'Conflict — paused');
  assert.equal(other.saved().sessionId, 'other-tab');
  assert.equal((await other.export()).sessionId, '00000000-0000-4000-8000-000000000001');
  assert.equal(other.saved().sessionId, 'other-tab');
});

test('crop coordinates are bounded; full-page and zoom controls redraw', () => {
  const data = bundle();
  data.tasks[0].bbox = [-20, -20, 1100, 2100];
  data.tasks[0].contextBbox = [-100, -100, 1200, 2200];
  const h = harness(data);
  h.open(); h.load();
  assert.deepEqual(h.drawCalls.at(-1).slice(1, 5), [0, 0, 1000, 2000]);
  h.$('fullPage').checked = true; h.$('fullPage').fire('change');
  h.$('zoom').value = '2'; h.$('zoom').fire('change');
  assert.equal(h.$('scanCanvas').style.width, '2000px');
  assert.equal(h.$('scanCanvas').style.height, '4000px');
});

test('a resized source scan blocks judgments instead of silently moving the target', () => {
  const h = harness();
  h.open();
  h.images.at(-1).naturalWidth = 900;
  h.load();
  assert.match(h.$('imageStatus').textContent, /dimensions differ/);
  assert.equal(h.$('startPause').disabled, true);
  assert.equal(h.$('scanCanvas').hidden, true);
  assert.equal(h.drawCalls.length, 0);
});

test('remote image URLs fail closed; exported filenames are safe', async () => {
  for (const href of ['https://example.com/a.png', '//example.com/a.png', 'javascript:alert(1)', '\\\\example.com\\a.png']) {
    const data = bundle(); data.pages[0].image.href = href;
    const h = harness(data);
    assert.equal(h.$('fatalError').hidden, false, href);
    assert.equal(h.images.length, 0);
  }
  const h = harness();
  h.open('../Ἑλληνικά/a:b?*'); h.load();
  const result = await h.export();
  assert.equal(result.reviewer, '../Ἑλληνικά/a:b?*');
  assert.match(h.downloads.at(-1).filename, /^review_[A-Za-z0-9_-]+_A_[A-Za-z0-9_-]+\.json$/);
  assert.equal(Number.isNaN(Date.parse(result.completedAt)), false);
});

test('default budget, empty arms, and paths with spaces are supported', async () => {
  const data = bundle();
  delete data.armSeconds;
  data.pages[0].image.href = 'images/Greek page.png';
  data.arms.B.taskIds = [];
  const h = harness(data);
  h.open(); h.load();
  assert.equal(h.$('remainingTime').textContent, '10:00');
  assert.equal(h.images[0].href, 'images/Greek page.png');
  h.open('Ada', 'B');
  assert.equal(h.$('sessionStatus').textContent, 'Queue complete');
  assert.equal(h.$('startPause').disabled, true);
  assert.equal((await h.export()).elapsedSeconds, 0);
});

test('empty-page transcription and uncertain decisions export report-compatible fields', async () => {
  const h = harness();
  h.open('Ada', 'B'); h.load(); h.start();
  h.set('decision', 'corrected');
  h.set('correctedText', 'ἄλφα\u2028βῆτα');
  h.set('recoveredRows', '2'); h.check('verified');
  h.elapse(123.456); h.submit(); h.load();
  h.set('decision', 'uncertain'); h.elapse(234.567); h.submit();
  const result = await h.export();
  assert.deepEqual(result.judgments.map(j => j.taskId), ['0002', '0000']);
  assert.equal(result.judgments[0].recoveredRows, 2);
  assert.equal(result.judgments[1].verified, false);
  assert.equal(result.judgments[1].correctedText, 'Ἐν ἀρχῇ');
  assert.equal(result.judgments[1].recoveredRows, 0);
  assert.ok(result.judgments.reduce((sum, j) => sum + j.seconds, 0) <= result.elapsedSeconds);
  const restored = harness(bundle(), { storage: h.storage });
  assert.equal(restored.saved('Ada', 'B').judgments.length, 2);
  assert.equal(restored.$('sessionStatus').textContent, 'Paused');
});

test('Correct preserves exact original newlines despite textarea normalization', () => {
  const data = bundle();
  data.tasks[0].text = 'ἄλφα\r\nβῆτα';
  const h = harness(data);
  h.open(); h.load();
  // Real textareas do this normalization automatically.
  h.$('originalText').value = 'ἄλφα\nβῆτα';
  h.$('correctedText').value = 'ἄλφα\nβῆτα';
  h.start(); h.correct(); h.elapse(10); h.submit();
  assert.equal(h.saved().judgments[0].correctedText, 'ἄλφα\r\nβῆτα');
});

test('Corrected cannot claim textarea newline normalization as a human edit', () => {
  for (const newline of ['\r\n', '\r']) {
    const data = bundle();
    data.tasks[0].text = `ἄλφα${newline}βῆτα`;
    const h = harness(data);
    h.open(); h.load();
    // The DOM shim does not normalize textarea newlines; real browsers do.
    h.$('originalText').value = 'ἄλφα\nβῆτα';
    h.$('correctedText').value = 'ἄλφα\nβῆτα';
    h.start(); h.set('decision', 'corrected'); h.check('verified');
    h.elapse(10); h.submit();
    assert.equal(h.saved().judgments.length, 0, JSON.stringify(newline));
    assert.match(h.$('judgmentError').textContent, /must differ/);
    h.set('correctedText', 'ἄλφα\nγάμμα');
    h.elapse(10); h.submit();
    assert.equal(h.saved().judgments.length, 1);
    assert.equal(h.saved().judgments[0].correctedText, 'ἄλφα\nγάμμα');
  }
});
