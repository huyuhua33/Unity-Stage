const ROUND_TAB = '輪次';
const SCORES_TAB = '成績';
const ROUND_HEADER = ['輪次 ID', '顯示名稱', '排除總榜'];
const SCORES_HEADER = ['成績編號', '輪次 ID', '暱稱', '通關毫秒', '登記時間', '排行榜'];
const EXHIBITION = 'exhibition';
const TOTAL = 'total';
const STAGE_BOARD = /^day[1-5]$/;
const ROUND_ID = /^[A-Za-z][A-Za-z0-9_-]{0,39}$/;
const RUN_ID = /^[0-9a-f]{32}$/;
const INVALID_NAME = /[\p{Cc}\p{Cf}\p{Zl}\p{Zp}]/u;

// Run from the editor of a script bound to the tournament spreadsheet.
function setupLeaderboard() {
  const spreadsheet = SpreadsheetApp.getActiveSpreadsheet();
  const properties = PropertiesService.getScriptProperties();
  properties.setProperty('LeaderboardSheetId', spreadsheet.getId());
  const rounds = initializeTab_(spreadsheet, ROUND_TAB, ROUND_HEADER);
  const scores = initializeTab_(spreadsheet, SCORES_TAB, SCORES_HEADER);
  const exclusionHeader = rounds.getRange(1, 3);
  if (exclusionHeader.isBlank()) exclusionHeader.setValue(ROUND_HEADER[2]).setFontWeight('bold');
  const boardHeader = scores.getRange(1, 6);
  if (boardHeader.isBlank()) boardHeader.setValue(SCORES_HEADER[5]).setFontWeight('bold');
  if (rounds.getLastRow() === 1) rounds.appendRow(['round-01', '第一輪']);
}

function doPost(event) {
  let lock;
  try {
    const raw = event && event.postData && event.postData.contents;
    if (!raw || raw.length > 2048) return reply_({ ok: false, error: 'request' });
    let request;
    try {
      request = JSON.parse(raw);
    } catch (error) {
      return reply_({ ok: false, error: 'request' });
    }
    if (!request || typeof request !== 'object') return reply_({ ok: false, error: 'request' });
    const properties = PropertiesService.getScriptProperties();
    const key = properties.getProperty('LeaderboardKey');
    if (!key || request.key !== key) return reply_({ ok: false, error: 'access' });

    const board = request.board || EXHIBITION;
    if (typeof board !== 'string' || (board !== EXHIBITION && board !== TOTAL && !STAGE_BOARD.test(board)))
      return reply_({ ok: false, error: 'board' });

    const spreadsheet = SpreadsheetApp.openById(properties.getProperty('LeaderboardSheetId'));
    const rounds = request.action === 'round' || board === EXHIBITION || (request.action === 'list' && board === TOTAL)
      ? readRounds_(spreadsheet.getSheetByName(ROUND_TAB)) : [];
    const current = rounds[rounds.length - 1];
    if ((request.action === 'round' || board === EXHIBITION) && !current)
      return reply_({ ok: false, error: 'rounds' });
    if (request.action === 'round') return reply_(roundResponse_(current));

    const scores = spreadsheet.getSheetByName(SCORES_TAB);
    if (request.action === 'list') {
      const response = board === EXHIBITION ? roundResponse_(current) : { ok: true, board };
      response.entries = readScores_(scores, board, current?.id, rounds);
      return reply_(response);
    }
    if (request.action !== 'submit') return reply_({ ok: false, error: 'request' });

    const name = typeof request.name === 'string' ? request.name.trim() : '';
    if (!name || name.length > 20 || INVALID_NAME.test(name)
        || typeof request.runId !== 'string' || !RUN_ID.test(request.runId)
        || !Number.isInteger(request.milliseconds) || request.milliseconds < 1
        || request.milliseconds > 2147483647) return reply_({ ok: false, error: 'score' });
    const round = board === EXHIBITION ? request.round : '';
    if (board === EXHIBITION && !rounds.some(value => value.id === round))
      return reply_({ ok: false, error: 'round' });

    lock = LockService.getScriptLock();
    if (!lock.tryLock(5000)) return reply_({ ok: false, error: 'busy' });
    return reply_(recordScore_(scores, request, name, board, round));
  } catch (error) {
    console.error(error.message);
    return reply_({ ok: false, error: 'server' });
  } finally {
    if (lock && lock.hasLock()) lock.releaseLock();
  }
}

function initializeTab_(spreadsheet, title, headers) {
  const sheet = spreadsheet.getSheetByName(title) || spreadsheet.insertSheet(title);
  if (sheet.getLastRow() === 0) {
    sheet.getRange(1, 1, 1, headers.length).setValues([headers]).setFontWeight('bold');
    sheet.setFrozenRows(1);
  }
  return sheet;
}

function readRounds_(sheet) {
  const count = sheet.getLastRow() - 1;
  if (count <= 0) return [];
  const seen = new Set();
  return sheet.getRange(2, 1, count, 3).getDisplayValues().filter(row => row.some(Boolean)).map(row => {
    const [id, name, exclude] = row.map(value => value.trim());
    if (!ROUND_ID.test(id) || !name || name.length > 40 || seen.has(id))
      throw new Error('Invalid or duplicate round in the round sheet.');
    seen.add(id);
    return { id, name, excludeFromTotal: exclude === '是' };
  });
}

function roundResponse_(round) {
  return { ok: true, board: EXHIBITION, round: round.id, roundName: round.name };
}

function readScores_(scores, board, round, rounds) {
  const count = scores.getLastRow() - 1;
  if (count <= 0) return [];
  const excluded = new Set(rounds.filter(item => item.excludeFromTotal).map(item => item.id));
  return scores.getRange(2, 1, count, 6).getValues()
    .filter(([id, scoreRound, name, time, , savedBoard]) => {
      if (!id || !name || !Number.isInteger(time) || time <= 0) return false;
      const category = savedBoard || EXHIBITION;
      if (board === EXHIBITION) return category === EXHIBITION && scoreRound === round;
      if (board === TOTAL) return category === TOTAL || (category === EXHIBITION && !excluded.has(scoreRound));
      return category === board;
    })
    .sort((a, b) => a[3] - b[3] || a[4] - b[4] || a[0].localeCompare(b[0]))
    .slice(0, 8)
    .map(([, , name, milliseconds]) => ({ name: String(name), milliseconds }));
}

function recordScore_(scores, request, name, board, round) {
  const id = 'run-' + request.runId;
  const lastRow = scores.getLastRow();
  const existing = lastRow > 1 && scores.getRange(2, 1, lastRow - 1, 1)
    .createTextFinder(id).matchEntireCell(true).matchCase(true).findNext();
  if (existing) {
    const [[savedRound, savedName, time, , savedBoard]] = scores.getRange(existing.getRow(), 2, 1, 5).getValues();
    const sameScore = savedRound === round && savedName === name && time === request.milliseconds
      && (savedBoard || EXHIBITION) === board;
    return sameScore ? { ok: true } : { ok: false, error: 'conflict' };
  }

  const row = lastRow + 1;
  if (row > scores.getMaxRows()) scores.insertRowsAfter(lastRow, 100);
  scores.getRange(row, 2).setValue(round);
  scores.getRange(row, 3).setRichTextValue(SpreadsheetApp.newRichTextValue().setText(name).build());
  scores.getRange(row, 4, 1, 3).setValues([[request.milliseconds, new Date(), board]]);
  SpreadsheetApp.flush();
  // Publish the row only after all fields were written. A partial row has no run ID.
  scores.getRange(row, 1).setValue(id);
  SpreadsheetApp.flush();
  return { ok: true };
}

function reply_(response) {
  return ContentService.createTextOutput(JSON.stringify(response)).setMimeType(ContentService.MimeType.JSON);
}
