'use strict';

const test = require('node:test');
const assert = require('node:assert/strict');
const { format, formatLocally, isChapterLine, findCurrentChapterIndex, getChapterLabel, getChapterReadStatus, getFileReadingStatus } = require('../wwwroot/paragraph-ai.js');

function mockResponse(joins) {
  return { ok: true, json: async () => ({ candidates: [{ content: { parts: [{ text: JSON.stringify({ joins }) }] } }] }) };
}

test('removes only selected newline runs while preserving all other characters', async () => {
  const source = '\r\n처지가 아\r\n\r\n니잖소.”\n\n다음 문단\t그대로\r끝\n';
  let request;
  const result = await format(source, 'test-key', { fetch: async (url, options) => {
    request = { ...options, url };
    return mockResponse([0]);
  } });
  assert.equal(result.text, '\r\n처지가 아니잖소.”\n\n다음 문단\t그대로\r끝\n');
  assert.equal(result.count, 1);
  assert.equal(result.text.replace(/[\r\n]/g, ''), source.replace(/[\r\n]/g, ''));
  assert.equal(request.headers['x-goog-api-key'], 'test-key');
  assert.ok(request.url.endsWith('/models/gemini-3.5-flash-lite:generateContent'));
  assert.equal(JSON.parse(request.body).generationConfig.responseMimeType, 'application/json');
});

test('covers boundaries across batches without losing content', async () => {
  const source = Array.from({ length: 164 }, (_, i) => `줄${i}`).join('\n');
  const sizes = [];
  const progress = [];
  const result = await format(source, 'key', { fetch: async (_, request) => {
    const body = JSON.parse(request.body);
    const input = JSON.parse(body.contents[0].parts[0].text);
    sizes.push(input.length);
    return mockResponse([0]);
  }, onProgress: done => progress.push(done) });
  assert.deepEqual(sizes, [80, 80, 3]);
  assert.equal(result.count, 3);
  assert.equal(result.text.replace(/[\r\n]/g, ''), source.replace(/[\r\n]/g, ''));
  assert.equal(progress.length, 3);
  assert.ok(progress[0] < progress[1] && progress[1] < progress[2]);
});

test('rejects invalid and failed API responses without a partial result', async () => {
  for (const joins of [[3], [0, 0], ['0']]) {
    await assert.rejects(format('아\n니', 'key', { fetch: async () => mockResponse(joins) }), /잘못된/);
  }
  await assert.rejects(format('아\n니', 'key', { fetch: async () => ({ ok: false, status: 429 }) }), /429/);
  await assert.rejects(format('아\n니', 'key', { fetch: async () => ({ ok: true, json: async () => ({ candidates: [] }) }) }), /결과를 반환하지/);
  let calls = 0;
  const source = Array.from({ length: 100 }, () => '글').join('\n');
  await assert.rejects(format(source, 'key', { fetch: async () => {
    calls++;
    return calls === 1 ? mockResponse([0]) : { ok: false, status: 429 };
  } }), /429/);
  assert.equal(calls, 2);
});

test('cancellation stops before the next request', async () => {
  const controller = new AbortController();
  let calls = 0;
  const source = Array.from({ length: 100 }, () => '글').join('\n');
  await assert.rejects(format(source, 'key', { signal: controller.signal, fetch: async () => {
    calls++;
    controller.abort();
    return mockResponse([0]);
  } }), { name: 'AbortError' });
  assert.equal(calls, 1);
});

test('local formatting merges only continuation lines and preserves standalone titles', () => {
  const source = '제1화 처음\n처지가 아\n니잖소.”\n다음 문단\n다음 내용.\n\n대괄호 제목\n[선택지]\n뒤 내용';
  const result = formatLocally(source);
  assert.equal(result.text, '제1화 처음\n\n처지가 아니잖소.”\n\n다음 문단다음 내용.\n\n대괄호 제목\n\n[선택지]\n\n뒤 내용');
  assert.equal(result.text.replace(/\n/g, ''), '제1화 처음처지가 아니잖소.”다음 문단다음 내용.대괄호 제목[선택지]뒤 내용');
});

test('local formatting joins split Hangul lines across blank source lines', () => {
  const source = '나올 처지가 아\n\n니잖소.”\n\n독립 세\n\n력이다';
  const result = formatLocally(source);
  assert.equal(result.text, '나올 처지가 아니잖소.”\n\n독립 세력이다');
  assert.ok(result.count >= 2);
});

test('chapter title detection recognizes Korean episode numbers without percentage false positives', () => {
  assert.equal(isChapterLine('154화 바가지'), true);
  assert.equal(isChapterLine('제154화 바가지'), true);
  assert.equal(isChapterLine('제154장 바가지'), true);
  assert.equal(isChapterLine('프롤로그'), true);
  assert.equal(isChapterLine('42.2%. 순간 최고 시청률은 무려 51%.'), false);
  assert.equal(isChapterLine('5.16 때든 12.12 때든, 통수권자가 지휘 대신 숨어버린 까닭에'), false);
  assert.equal(isChapterLine('CHAPTER 154 바가지'), true);
  assert.equal(isChapterLine('1. 제목'), false);
  assert.equal(isChapterLine('1. 제목', true), true);
  assert.equal(isChapterLine('2. (제목)', true), true);
  assert.equal(isChapterLine('1) 제목', true), true);
  assert.equal(isChapterLine('1. 글', true), true);
  assert.equal(isChapterLine('42.2%. 순간 최고 시청률', true), false);
});

test('finds the latest chapter start at or below the current offset', () => {
  const chapters = [{ charStart: 100 }, { charStart: 500 }, { charStart: 900 }];
  assert.equal(findCurrentChapterIndex(chapters, 99), -1);
  assert.equal(findCurrentChapterIndex(chapters, 100), 0);
  assert.equal(findCurrentChapterIndex(chapters, 499), 0);
  assert.equal(findCurrentChapterIndex(chapters, 700), 1);
  assert.equal(findCurrentChapterIndex(chapters, 10000), 2);
  assert.equal(findCurrentChapterIndex([], 100), -1);
});

test('chapter label and read status reflect the current offset', () => {
  const chapters = [
    { title: '154화 바가지', charStart: 100 },
    { title: '155화 자업자득', charStart: 500 },
    { title: '프롤로그', charStart: 900 }
  ];
  assert.equal(getChapterLabel(chapters[0]), '154화');
  assert.equal(getChapterLabel(chapters[2]), '프롤로그');
  assert.equal(getChapterReadStatus(chapters, 99, 0), 'unread');
  assert.equal(getChapterReadStatus(chapters, 499, 0), 'current');
  assert.equal(getChapterReadStatus(chapters, 500, 0), 'read');
  assert.equal(getChapterReadStatus(chapters, 500, 1), 'current');
  assert.equal(getChapterReadStatus(chapters, 700, 2), 'unread');
});

test('file library status changes at 1% and 95%', () => {
  assert.equal(getFileReadingStatus(0).key, 'new');
  assert.equal(getFileReadingStatus(0.99).key, 'new');
  assert.equal(getFileReadingStatus(1).key, 'reading');
  assert.equal(getFileReadingStatus(94.99).key, 'reading');
  assert.equal(getFileReadingStatus(95).key, 'complete');
  assert.equal(getFileReadingStatus(130).percent, 100);
});

test('mobile toolbar markup keeps state-specific controls and no-wrap styles', () => {
  const fs = require('node:fs');
  const path = require('node:path');
  const html = fs.readFileSync(path.join(__dirname, '../wwwroot/index.html'), 'utf8');
  assert.ok(html.includes('data-view="library"] .reader-only'));
  assert.ok(html.includes('max-width: 768px'));
  assert.ok(html.includes('white-space: nowrap'));
  assert.ok(html.includes('flex-shrink: 0'));
  assert.ok(html.includes('id="mobileMoreMenu"'));
  assert.ok(html.includes('readerWrapper.classList.add(\'hidden\')'));
  assert.ok(html.includes("syncToolbarView('reader')"));
});

test('reader toolbar uses one visibility state and guarded center tap', () => {
  const fs = require('node:fs');
  const path = require('node:path');
  const html = fs.readFileSync(path.join(__dirname, '../wwwroot/index.html'), 'utf8');
  assert.ok(html.includes('isToolbarVisible: true'));
  assert.ok(html.includes("state.isToolbarVisible = visible"));
  assert.ok(html.includes("setToolbarVisibility(!state.isToolbarVisible)"));
  assert.ok(html.includes("window.getSelection().toString().length > 0"));
  assert.ok(html.includes('state.toolbarTransitionLocked'));
  assert.ok(html.includes('state.pointerGesture.multiTouch'));
  assert.ok(html.includes('min-width: 44px'));
  assert.ok(html.includes('mobile-more-button + #btnOpenFile'));
  assert.match(html, /\.mobile-more-button \+[\s\S]*?margin-left: 4px/);
});

test('text with no internal line breaks needs no API call', async () => {
  const result = await format('\n문장\r\n', 'key', { fetch: async () => { throw new Error('unexpected request'); } });
  assert.deepEqual(result, { text: '\n문장\r\n', count: 0 });
});
