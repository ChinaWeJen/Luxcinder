import os, re, sys, pathlib, codecs
from collections import defaultdict

ROOT = pathlib.Path('.')
SKIP_DIRS = {'.git', 'bin', 'obj', '.tmp', '.vs', 'node_modules'}
TEXT_EXTS = {
    '.cs','.json','.hjson','.lang','.txt','.md','.yml','.yaml','.ini','.cfg','.toml',
    '.props','.targets','.csproj','.sln','.xml','.config','.editorconfig','.gitattributes',
    '.gradle','.java','.kt','.kts','.js','.ts','.tsx','.jsx','.css','.scss','.less',
    '.hpp','.h','.c','.cpp','.rs','.py','.ps1','.bat','.cmd'
}

CJK_RE = re.compile(r'[\u3400-\u4DBF\u4E00-\u9FFF\uF900-\uFAFF]')

MOJI_CHARS = [
    '�','锟斤拷','Ã','Â','â','¤','¢','€','™','œ','ž','ï¿½'
]

SUSPECT_RE = re.compile(r'[�]|锟斤拷|Ã.|Â.|â..|ï¿½')

CONTROL_RE = re.compile(r'[\x00-\x08\x0B\x0C\x0E-\x1F]')


def score(text: str):
    cjk = len(CJK_RE.findall(text))
    bad = 0
    for m in MOJI_CHARS:
        bad += text.count(m)
    repl = text.count('�')
    ctrl = len(CONTROL_RE.findall(text))
    return cjk * 3 - bad * 4 - repl * 10 - ctrl * 6, cjk, bad, repl, ctrl


def is_text_candidate(path: pathlib.Path):
    if path.suffix.lower() in TEXT_EXTS:
        return True
    return False


def decode_utf8_strict(data: bytes):
    try:
        return data.decode('utf-8'), True
    except UnicodeDecodeError:
        return None, False


def decode_utf16_if_bom(data: bytes):
    if data.startswith(codecs.BOM_UTF16_LE) or data.startswith(codecs.BOM_UTF16_BE):
        try:
            return data.decode('utf-16')
        except UnicodeDecodeError:
            return None
    return None


def fix_line(line: str):
    if not SUSPECT_RE.search(line):
        return line, False, None

    base_score, base_cjk, base_bad, base_repl, base_ctrl = score(line)

    candidates = []
    for enc in ('latin1', 'cp1252', 'gbk'):
        try:
            cand = line.encode(enc).decode('utf-8')
        except (UnicodeEncodeError, UnicodeDecodeError):
            continue
        cand_score, cand_cjk, cand_bad, cand_repl, cand_ctrl = score(cand)
        candidates.append((cand_score, cand_cjk, cand_bad, cand_repl, cand_ctrl, enc, cand))

    if not candidates:
        return line, False, None

    candidates.sort(reverse=True, key=lambda x: x[0])
    best_score, best_cjk, best_bad, best_repl, best_ctrl, best_enc, best = candidates[0]

    if best_score > base_score + 5 and best_bad <= base_bad and best_repl <= base_repl:
        if best_cjk > base_cjk or (best_bad < base_bad) or (best_repl < base_repl):
            if best_ctrl <= base_ctrl:
                return best, True, best_enc

    return line, False, None


changed_files = []
unchanged_suspects = []
non_utf8_files = []

for path in ROOT.rglob('*'):
    if not path.is_file():
        continue
    if any(part in SKIP_DIRS for part in path.parts):
        continue
    if not is_text_candidate(path):
        continue

    data = path.read_bytes()
    if b'\x00' in data:
        continue

    bom = b''
    if data.startswith(codecs.BOM_UTF8):
        bom = codecs.BOM_UTF8
        data_wo = data[len(bom):]
    else:
        data_wo = data

    text, ok = decode_utf8_strict(data_wo)
    if not ok:
        utf16_text = decode_utf16_if_bom(data)
        if utf16_text is not None:
            continue
        try:
            text_gbk = data_wo.decode('gbk')
        except UnicodeDecodeError:
            non_utf8_files.append(str(path))
            continue
        s, cjk, bad, repl, ctrl = score(text_gbk)
        if cjk == 0 and bad == 0:
            non_utf8_files.append(str(path))
            continue
        new_data = bom + text_gbk.encode('utf-8')
        if new_data != data:
            path.write_bytes(new_data)
            changed_files.append((str(path), 'gbk->utf8', None))
        continue

    lines = text.splitlines(True)
    changed = False
    enc_used = defaultdict(int)
    new_lines = []
    for line in lines:
        fixed, did, enc = fix_line(line)
        if did:
            changed = True
            if enc:
                enc_used[enc] += 1
        new_lines.append(fixed)

    if changed:
        new_text = ''.join(new_lines)
        new_data = bom + new_text.encode('utf-8')
        if new_data != data:
            path.write_bytes(new_data)
            enc_summary = ','.join(f"{k}:{v}" for k,v in sorted(enc_used.items()))
            changed_files.append((str(path), 'line-fix', enc_summary or None))
    else:
        if SUSPECT_RE.search(text):
            unchanged_suspects.append(str(path))

print('CHANGED', len(changed_files))
for p, mode, info in changed_files:
    if info:
        print(f'  {p}  [{mode} {info}]')
    else:
        print(f'  {p}  [{mode}]')

print('SUSPECT_UNCHANGED', len(unchanged_suspects))
for p in unchanged_suspects:
    print(f'  {p}')

print('NON_UTF8_UNCHANGED', len(non_utf8_files))
for p in non_utf8_files:
    print(f'  {p}')
