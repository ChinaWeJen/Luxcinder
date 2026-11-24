const el = (id) => document.getElementById(id);
const state = {
  shader: null, params: {}, schema: [], timer: null,
  snapshotA: null, fxMtime: 0, watcher: null,
};

const DEFAULTS = {
  PortalOrbit: { uProgress: 0.75, uSpriteSize: [512, 512], uColorMain: [0.62, 0.38, 0.10], uColorSecondary: [1.0, 0.86, 0.48] },
  ArenaMetaball: { uOpacity: 1.0, uScroll: [0.2, 0], uFadeDir: [0, 1], uColorMain: [0.42, 0.13, 0.78], uColorSecondary: [0.93, 0.70, 1.0] },
};

const LABELS = {
  uTime: '时间', uProgress: '进度', uOpacity: '不透明度', uColorMain: '主色', uColorSecondary: '次色',
  uDeep: '液心', uLight: '透光', uFlow: '流速', uScroll: '滚动', uFadeDir: '衰减方向', uSpriteSize: '尺寸',
  uCharge: '充能', uBurst: '爆开', uNoise: '噪声', uSaturation: '饱和度', uIntensity: '强度',
};

const isColor = (n) => /color/i.test(n) || n === 'uDeep' || n === 'uLight' || /tint/i.test(n);
const isUnit = (n) => /progress|opacity|charge|burst|saturation|intensity/i.test(n);

// ---------- shader 列表 ----------
async function loadList() {
  const { shaders } = await (await fetch('/shaders')).json();
  const ul = el('shaderList');
  ul.innerHTML = '';
  shaders.forEach((n) => {
    const li = document.createElement('li');
    li.textContent = n;
    li.onclick = () => selectShader(n, li);
    ul.appendChild(li);
  });
  if (shaders.length) selectShader(shaders[0], ul.firstChild);
}

async function selectShader(name, node) {
  document.querySelectorAll('#shaderList li').forEach((n) => n.classList.remove('on'));
  if (node) node.classList.add('on');
  state.shader = name;
  state.snapshotA = null;

  let schema = [];
  let recipe = null;
  try {
    const data = await (await fetch('/params?shader=' + encodeURIComponent(name))).json();
    schema = data.params || [];
    recipe = data.recipe || null;
  } catch (e) { console.error(e); }

  if (recipe) applyRecipe(recipe);

  state.schema = schema;
  const defaults = DEFAULTS[name] || {};
  state.params = {};
  schema.forEach((p) => {
    const d = defaults[p.name];
    state.params[p.name] = d !== undefined ? JSON.parse(JSON.stringify(d)) : (p.value ?? 0);
  });

  buildParams();
  loadPresets();
  watchFx();
  render();
}

function setSelect(id, value) {
  const sel = el(id);
  if (!value) { sel.value = sel.options[0]?.value ?? ''; return; }
  if (![...sel.options].some((o) => o.value === value)) {
    const o = document.createElement('option');
    o.value = value; o.textContent = value;
    sel.appendChild(o);
  }
  sel.value = value;
}

function applyRecipe(recipe) {
  setSelect('shape', recipe.shape || 'full');
  if (recipe.blend) setSelect('blend', recipe.blend);
  setSelect('texture', recipe.texture || '');
}

// ---------- 参数面板 ----------
function buildParams() {
  const box = el('paramList');
  box.innerHTML = '';
  if (!state.schema.length) {
    box.innerHTML = '<p class="tip">这个 shader 没有可调参数（或不是 SpriteBatch 契约）。</p>';
    return;
  }

  state.schema.forEach((p) => {
    const value = state.params[p.name];
    if (value === null || value === undefined) return;

    const wrap = document.createElement('div');
    wrap.className = 'param';
    const head = document.createElement('div');
    head.className = 'name';
    const valSpan = document.createElement('span');
    valSpan.className = 'val';
    head.append(Object.assign(document.createElement('span'), { textContent: LABELS[p.name] || p.name }), valSpan);
    wrap.appendChild(head);

    const indices = Array.isArray(value) ? value.map((_, i) => i) : [null];
    indices.forEach((i) => {
      const input = document.createElement('input');
      input.type = 'range';
      input.min = isColor(p.name) ? 0 : (isUnit(p.name) ? 0 : -2);
      input.max = isColor(p.name) ? 1 : (isUnit(p.name) ? 1 : 2);
      input.step = 0.01;
      input.value = i === null ? value : value[i];
      input.oninput = () => {
        if (i === null) state.params[p.name] = parseFloat(input.value);
        else state.params[p.name][i] = parseFloat(input.value);
        updateVal();
        queueRender();
      };
      wrap.appendChild(input);
    });

    function updateVal() {
      const v = state.params[p.name];
      valSpan.textContent = Array.isArray(v) ? v.map((x) => x.toFixed(2)).join(', ') : Number(v).toFixed(2);
    }
    updateVal();
    box.appendChild(wrap);
  });
}

function queueRender() { clearTimeout(state.timer); state.timer = setTimeout(render, 80); }

// ---------- 渲染 ----------
async function render() {
  if (!state.shader) return;
  el('busy').classList.add('on');
  try {
    const png = await renderOnce(state.params);
    if (png) el('preview').src = png;
    if (el('abToggle').checked && state.snapshotA) el('previewA').src = state.snapshotA;
  } finally { el('busy').classList.remove('on'); }
}

async function renderOnce(params) {
  const res = await fetch('/render', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({
      shader: state.shader,
      params,
      blend: el('blend').value,
      shape: el('shape').value,
      texture: el('texture').value,
    }),
  });
  const text = await res.text();
  try { return JSON.parse(text).png || null; } catch { return null; }
}

// ---------- A/B ----------
function syncAbView() {
  const on = el('abToggle').checked;
  el('abBox').classList.toggle('on', on);
}
el('abToggle').onchange = () => { syncAbView(); render(); };
el('snapA').onclick = () => {
  state.snapshotA = el('preview').src || null;
  el('abToggle').checked = true;
  syncAbView();
  render();
};

// ---------- 自动重编（存盘即编） ----------
async function watchFx() {
  clearInterval(state.watcher);
  if (!state.shader) return;
  state.fxMtime = await fxMtime();
  state.watcher = setInterval(async () => {
    if (!el('autoReload').checked || !state.shader) return;
    const m = await fxMtime();
    if (m && m !== state.fxMtime) {
      state.fxMtime = m;
      await fetch('/reload?shader=' + encodeURIComponent(state.shader), { method: 'POST' });
      await selectShader(state.shader, document.querySelector('#shaderList li.on'));
    }
  }, 900);
}

async function fxMtime() {
  try {
    const r = await (await fetch('/fxmtime?shader=' + encodeURIComponent(state.shader))).json();
    return r.mtime || 0;
  } catch { return 0; }
}

// ---------- 预设 ----------
const presetKey = () => 'shaderlab:preset:' + state.shader;

function loadPresets() {
  const sel = el('presetList');
  sel.innerHTML = '';
  const all = JSON.parse(localStorage.getItem(presetKey()) || '{}');
  Object.keys(all).forEach((name) => {
    const o = document.createElement('option');
    o.value = name; o.textContent = name;
    sel.appendChild(o);
  });
  sel.onchange = () => {
    const data = JSON.parse(localStorage.getItem(presetKey()) || '{}')[sel.value];
    if (!data) return;
    state.params = JSON.parse(JSON.stringify(data));
    buildParams();
    render();
  };
}

el('presetSave').onclick = () => {
  const name = prompt('预设名：');
  if (!name) return;
  const all = JSON.parse(localStorage.getItem(presetKey()) || '{}');
  all[name] = state.params;
  localStorage.setItem(presetKey(), JSON.stringify(all));
  loadPresets();
};

el('presetDel').onclick = () => {
  const name = el('presetList').value;
  if (!name) return;
  const all = JSON.parse(localStorage.getItem(presetKey()) || '{}');
  delete all[name];
  localStorage.setItem(presetKey(), JSON.stringify(all));
  loadPresets();
};

// ---------- 导出条带 ----------
el('export').onclick = async () => {
  const n = 8;
  const frames = [];
  const base = JSON.parse(JSON.stringify(state.params));
  for (let i = 0; i < n; i++) {
    const p = JSON.parse(JSON.stringify(base));
    if ('uTime' in p) p.uTime = i * 0.35;
    const png = await renderOnce(p);
    if (png) frames.push(png);
  }
  if (!frames.length) return;

  const imgs = await Promise.all(frames.map((src) => new Promise((res) => {
    const im = new Image(); im.onload = () => res(im); im.src = src;
  })));
  const w = imgs[0].width, h = imgs[0].height;
  const canvas = document.createElement('canvas');
  canvas.width = w; canvas.height = h;
  const ctx = canvas.getContext('2d');
  ctx.drawImage(imgs[0], 0, 0);

  const strip = document.createElement('canvas');
  strip.width = w * imgs.length; strip.height = h;
  const sctx = strip.getContext('2d');
  imgs.forEach((im, i) => sctx.drawImage(im, i * w, 0));

  const a = document.createElement('a');
  a.download = (state.shader || 'shader') + '-strip.png';
  a.href = strip.toDataURL('image/png');
  a.click();
};

// ---------- 初始化 ----------
el('shape').onchange = () => render();
el('blend').onchange = () => render();
el('texture').onchange = () => render();
el('reset').onclick = () => {
  const defaults = DEFAULTS[state.shader] || {};
  state.params = {};
  state.schema.forEach((p) => {
    const d = defaults[p.name];
    state.params[p.name] = d !== undefined ? JSON.parse(JSON.stringify(d)) : (p.value ?? 0);
  });
  buildParams();
  render();
};

el('reload').onclick = async () => {
  await fetch('/reload?shader=' + encodeURIComponent(state.shader || ''), { method: 'POST' });
  await selectShader(state.shader, document.querySelector('#shaderList li.on'));
};

async function loadTextures() {
  try {
    const { textures } = await (await fetch('/textures')).json();
    const sel = el('texture');
    sel.innerHTML = '<option value="">（默认 Perlin）</option>'
      + '<option value="@glyph">@ 文字遮罩</option>'
      + '<option value="@circle">@ 圆形遮罩</option>'
      + '<option value="@bar">@ 横条遮罩</option>';
    (textures || []).forEach((n) => {
      const o = document.createElement('option');
      o.value = n; o.textContent = n;
      sel.appendChild(o);
    });
  } catch (e) { console.error(e); }
}

loadTextures();
syncAbView();
loadList();
