// UI <-> host bridge over WebView2 web messages (JSON). The host owns all state.
const host = window.chrome.webview;
const $ = (id) => document.getElementById(id);

let saved = null;   // settings as last persisted
let draft = null;   // settings being edited
let models = [];

// ---------- navigation ----------
document.querySelectorAll('.nav-item').forEach((item) =>
  item.addEventListener('click', () => {
    document.querySelectorAll('.nav-item').forEach((i) => i.classList.toggle('active', i === item));
    document.querySelectorAll('.section').forEach((s) => s.classList.toggle('active', s.id === item.dataset.section));
  }));

// ---------- field binding ----------
const getPath = (obj, path) => path.split('.').reduce((o, k) => o[k], obj);
const setPath = (obj, path, value) => {
  const keys = path.split('.');
  const last = keys.pop();
  keys.reduce((o, k) => o[k], obj)[last] = value;
};

function render() {
  document.querySelectorAll('[data-field]').forEach((el) => {
    const value = getPath(draft, el.dataset.field);
    if (el.classList.contains('hotkey')) el.textContent = value;
    else if (el.type === 'checkbox') el.checked = value;
    else if (el.tagName === 'TEXTAREA') el.value = value.join('\n');
    else el.value = value;
  });
  renderModels();
  updateSaveBar();
}

document.querySelectorAll('input[data-field], select[data-field], textarea[data-field]').forEach((el) =>
  el.addEventListener('input', () => {
    let value = el.value;
    if (el.type === 'checkbox') value = el.checked;
    else if (el.type === 'number') value = Number(el.value) || 0;
    else if (el.tagName === 'TEXTAREA') value = el.value.split('\n').map((l) => l.trim()).filter(Boolean);
    setPath(draft, el.dataset.field, value);
    updateSaveBar();
  }));

const PROVIDER_HINTS = {
  ClaudeCode: 'Uses the installed Claude Code CLI and its login (e.g. Pro/Max subscription). No API credits.',
  Api: 'Uses Anthropic API credits (API key, ANTHROPIC_API_KEY or ant auth login).',
};

function updateProvider() {
  const provider = draft.postProcessing.provider;
  $('provider-hint').textContent = PROVIDER_HINTS[provider];
  $('api-key-row').hidden = provider !== 'Api';
}

function updateSaveBar() {
  updateProvider();
  const dirty = JSON.stringify(draft) !== JSON.stringify(saved);
  $('savebar').hidden = !dirty;
  $('savebar').classList.remove('invalid');
  $('save-message').textContent = 'Unsaved changes. Saving restarts VoiceTyper.';
}

$('discard').addEventListener('click', () => { draft = structuredClone(saved); render(); });
$('save').addEventListener('click', () => host.postMessage({ type: 'save', settings: draft }));

// ---------- hotkey capture ----------
const MODIFIERS = ['Control', 'Alt', 'Shift', 'Meta'];

function keyName(e) {
  if (e.code === 'Space') return 'Space';
  if (/^Key[A-Z]$/.test(e.code)) return e.code.slice(3);
  if (/^Digit[0-9]$/.test(e.code)) return e.code.slice(5);
  if (/^F([1-9]|1[0-9]|2[0-4])$/.test(e.code)) return e.code;
  return null;
}

document.querySelectorAll('.hotkey').forEach((button) => {
  button.addEventListener('click', () => {
    button.classList.add('capturing');
    button.textContent = 'Press keys... (Esc to cancel)';
  });
  button.addEventListener('blur', () => { button.classList.remove('capturing'); render(); });
  button.addEventListener('keydown', (e) => {
    if (!button.classList.contains('capturing')) return;
    e.preventDefault();
    if (e.key === 'Escape') { button.blur(); return; }
    if (MODIFIERS.includes(e.key)) return;
    const key = keyName(e);
    if (!key) return;
    const parts = [];
    if (e.ctrlKey) parts.push('Ctrl');
    if (e.altKey) parts.push('Alt');
    if (e.shiftKey) parts.push('Shift');
    if (e.metaKey) parts.push('Win');
    parts.push(key);
    setPath(draft, button.dataset.field, parts.join('+'));
    button.blur();
  });
});

// ---------- models ----------
function renderModels() {
  const list = $('model-list');
  list.replaceChildren(...models.map((m) => {
    const card = document.createElement('div');
    card.className = 'model' + (m.url === draft.modelUrl ? ' selected' : '');
    const name = document.createElement('div');
    name.className = 'label';
    name.textContent = m.name;
    const badge = document.createElement('span');
    badge.className = 'badge' + (m.downloaded ? ' ok' : '');
    badge.textContent = m.url === saved.modelUrl ? 'In use' : m.downloaded ? 'Downloaded' : 'Downloads on save';
    card.append(name, badge);
    card.addEventListener('click', () => { draft.modelUrl = m.url; render(); });
    return card;
  }));
}

$('open-models').addEventListener('click', () => host.postMessage({ type: 'openModelsFolder' }));

// ---------- status ----------
const LABELS = { loading: 'Loading model...', idle: 'Ready', recording: 'Recording...', transcribing: 'Transcribing...' };

function setState(state, label) {
  for (const dot of [$('status-dot'), $('status-dot-big')]) dot.className = dot.className.replace(/\bstate-\w+/g, '').trim() + ' state-' + state;
  $('status-label').textContent = label ?? LABELS[state];
  $('status-title').textContent = label ?? LABELS[state];
  if (state === 'recording') $('error').hidden = true;
  updateToggle(state);
}

// Hands-free button mirrors the dictation state. Started/stopped from here, the text goes to the clipboard
// (this window has focus); with the shortcut it is pasted at the cursor.
function updateToggle(state) {
  const button = $('toggle');
  const recording = state === 'recording';
  button.textContent = recording ? 'Stop & transcribe' : state === 'transcribing' ? 'Transcribing...' : 'Start dictation';
  button.classList.toggle('stop', recording);
  button.disabled = state === 'loading' || state === 'transcribing';
  const hotkey = saved ? saved.handsFree.hotkey : '';
  $('toggle-hint').textContent = recording
    ? `Recording... press ${hotkey} in any app to stop and paste there.`
    : `Tip: press ${hotkey} in any app instead. Started here, the text goes to the clipboard.`;
}

$('toggle').addEventListener('click', () => host.postMessage({ type: 'toggle' }));

function setText(text) {
  $('last-text').textContent = text;
}

$('copy').addEventListener('click', () => {
  const text = $('last-text').textContent;
  if (text && text !== 'Nothing yet.') host.postMessage({ type: 'copy', text });
});

// ---------- window size ----------
// Measures the tallest section (with the error box shown, its largest state) and asks the host
// to size the fixed window so nothing ever needs scrolling.
function fitWindow() {
  const main = document.querySelector('main');
  const error = $('error');
  const errorHidden = error.hidden;
  error.hidden = false;
  if (!error.textContent) error.textContent = 'Error';
  const apiKeyRow = $('api-key-row');
  const apiKeyHidden = apiKeyRow.hidden;
  apiKeyRow.hidden = false;

  const sections = [...document.querySelectorAll('.section')];
  const active = sections.find((s) => s.classList.contains('active'));
  let tallest = 0;
  for (const s of sections) {
    sections.forEach((o) => o.classList.toggle('active', o === s));
    tallest = Math.max(tallest, s.offsetHeight);
  }
  sections.forEach((o) => o.classList.toggle('active', o === active));

  if (error.textContent === 'Error') error.textContent = '';
  error.hidden = errorHidden;
  apiKeyRow.hidden = apiKeyHidden;

  const style = getComputedStyle(main);
  host.postMessage({ type: 'fit', height: Math.ceil(tallest + parseFloat(style.paddingTop) + parseFloat(style.paddingBottom)) });
}

// ---------- host messages ----------
host.addEventListener('message', ({ data }) => {
  switch (data.type) {
    case 'init':
      saved = data.settings;
      draft = structuredClone(saved);
      models = data.models;
      $('version').textContent = data.version;
      setState(data.state);
      updateToggle(data.state);
      if (data.lastText) setText(data.lastText);
      if (data.error) { $('error').textContent = data.error; $('error').hidden = false; }
      render();
      fitWindow();
      break;
    case 'state':
      setState(data.state);
      break;
    case 'progress':
      setState('loading', `Downloading model... ${Math.round(data.value * 100)}%`);
      break;
    case 'text':
      setText(data.text);
      break;
    case 'error':
      $('error').textContent = data.message;
      $('error').hidden = false;
      break;
    case 'saveError':
      $('savebar').classList.add('invalid');
      $('save-message').textContent = data.message;
      break;
  }
});

host.postMessage({ type: 'ready' });
