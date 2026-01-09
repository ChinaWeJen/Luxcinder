import 'luxflow_script.dart';

class LuxFlowParseResult {
  const LuxFlowParseResult({
    required this.script,
    required this.hasUnsupported,
  });

  final LuxFlowScript script;
  final bool hasUnsupported;
}

class LuxFlowLintIssue {
  const LuxFlowLintIssue({required this.message, required this.nodeIndex});

  final String message;
  final int nodeIndex;

  @override
  String toString() => message;
}

class LuxFlowCodec {
  static LuxFlowParseResult parse(String text) {
    final normalized = text.replaceAll('\r\n', '\n').replaceAll('\r', '\n');
    final lines = normalized.split('\n');

    final nodes = <LuxFlowNode>[];
    var hasUnsupported = false;

    var pendingSpeaker = '';

    var i = 0;
    while (i < lines.length) {
      final raw = lines[i];
      i++;

      final trimmed = raw.trim();
      if (trimmed.isEmpty) continue;

      if (trimmed.startsWith('#')) {
        final content = trimmed.substring(1);
        final speakerPrefix = 'speaker:';
        if (content.trimLeft().toLowerCase().startsWith(speakerPrefix)) {
          pendingSpeaker = content
              .trimLeft()
              .substring(speakerPrefix.length)
              .trim();
          continue;
        }
        nodes.add(LuxFlowComment(content.trimRight()));
        continue;
      }

      if (_startsWithWord(trimmed, 'label')) {
        final rest = trimmed.substring('label'.length).trim();
        if (rest.isEmpty) {
          hasUnsupported = true;
          nodes.add(LuxFlowUnknown(raw));
          continue;
        }
        nodes.add(LuxFlowLabel(rest));
        continue;
      }

      if (_startsWithWord(trimmed, 'say')) {
        final rest = trimmed.substring('say'.length).trim();
        if (rest.isEmpty) {
          hasUnsupported = true;
          nodes.add(LuxFlowUnknown(raw));
          continue;
        }
        final textValue = _parseTextToken(rest);
        nodes.add(
          LuxFlowSay(
            text: textValue,
            speaker: pendingSpeaker.trim().isEmpty
                ? null
                : pendingSpeaker.trim(),
          ),
        );
        pendingSpeaker = '';
        continue;
      }

      if (_startsWithWord(trimmed, 'call')) {
        final tokens = _tokenize(trimmed);
        if (tokens.length < 2) {
          hasUnsupported = true;
          nodes.add(LuxFlowUnknown(raw));
          continue;
        }
        final name = tokens[1];
        final args = <String>[];
        for (final t in tokens.skip(2)) {
          args.add(_unquote(t));
        }
        nodes.add(LuxFlowCall(name: name, args: args));
        pendingSpeaker = '';
        continue;
      }

      if (_startsWithWord(trimmed, 'jump')) {
        final rest = trimmed.substring('jump'.length).trim();
        if (rest.isEmpty) {
          hasUnsupported = true;
          nodes.add(LuxFlowUnknown(raw));
          continue;
        }
        nodes.add(LuxFlowJump(rest));
        pendingSpeaker = '';
        continue;
      }

      if (_startsWithWord(trimmed, 'set')) {
        // set foo = "bar"
        final tokens = _tokenize(trimmed);
        final eqIndex = tokens.indexOf('=');
        if (tokens.length < 4 || eqIndex != 2) {
          hasUnsupported = true;
          nodes.add(LuxFlowUnknown(raw));
          continue;
        }
        final name = tokens[1];
        final value = _unquote(tokens[3]);
        nodes.add(LuxFlowSet(name: name, value: value));
        pendingSpeaker = '';
        continue;
      }

      if (_startsWithWord(trimmed, 'if')) {
        final rest = trimmed.substring('if'.length).trim();
        if (rest.isEmpty) {
          hasUnsupported = true;
          nodes.add(LuxFlowUnknown(raw));
          continue;
        }
        nodes.add(LuxFlowIf(rest));
        pendingSpeaker = '';
        continue;
      }

      if (trimmed.toLowerCase() == 'else') {
        nodes.add(const LuxFlowElse());
        pendingSpeaker = '';
        continue;
      }

      if (trimmed.toLowerCase() == 'endif') {
        nodes.add(const LuxFlowEndIf());
        pendingSpeaker = '';
        continue;
      }

      if (trimmed.toLowerCase() == 'choice') {
        final options = <LuxFlowChoiceOption>[];
        while (i < lines.length) {
          final optRaw = lines[i];
          i++;

          final opt = optRaw.trim();
          if (opt.isEmpty || opt.startsWith('#')) continue;
          if (opt.toLowerCase() == 'endchoice') break;

          final tokens = _tokenize(opt);
          if (tokens.length < 4 ||
              tokens[0].toLowerCase() != 'option' ||
              tokens[tokens.length - 2] != '->') {
            hasUnsupported = true;
            options.add(
              LuxFlowChoiceOption(text: opt, target: '__parse_error__'),
            );
            continue;
          }

          final textToken = tokens[1];
          final textValue = _parseTextToken(textToken);
          final target = tokens.last;
          options.add(LuxFlowChoiceOption(text: textValue, target: target));
        }

        nodes.add(LuxFlowChoice(options: options));
        pendingSpeaker = '';
        continue;
      }

      if (trimmed.toLowerCase() == 'end') {
        nodes.add(const LuxFlowEnd());
        pendingSpeaker = '';
        continue;
      }

      // Unrecognized
      hasUnsupported = true;
      nodes.add(LuxFlowUnknown(raw));
      pendingSpeaker = '';
    }

    return LuxFlowParseResult(
      script: LuxFlowScript(nodes: nodes),
      hasUnsupported: hasUnsupported,
    );
  }

  static String encode(LuxFlowScript script) {
    final lines = <String>[];
    for (final node in script.nodes) {
      switch (node) {
        case LuxFlowComment(:final text):
          lines.add('# ${text.trimRight()}');
        case LuxFlowLabel(:final name):
          lines.add('label ${name.trim()}');
        case LuxFlowSay(:final text, :final speaker):
          if (speaker != null && speaker.trim().isNotEmpty) {
            lines.add('# speaker: ${speaker.trim()}');
          }
          lines.add('say ${_formatText(text)}');
        case LuxFlowCall(:final name, :final args):
          final a = args.isEmpty
              ? ''
              : ' ${args.map((v) => _quoteIfNeeded(v)).join(' ')}';
          lines.add('call ${name.trim()}$a');
        case LuxFlowJump(:final target):
          lines.add('jump ${target.trim()}');
        case LuxFlowSet(:final name, :final value):
          lines.add('set ${name.trim()} = ${_quoteIfNeeded(value)}');
        case LuxFlowIf(:final condition):
          lines.add('if ${condition.trim()}');
        case LuxFlowElse():
          lines.add('else');
        case LuxFlowEndIf():
          lines.add('endif');
        case LuxFlowChoice(:final options):
          lines.add('choice');
          for (final opt in options) {
            lines.add(
              '  option ${_formatText(opt.text)} -> ${opt.target.trim()}',
            );
          }
          lines.add('endchoice');
        case LuxFlowEnd():
          lines.add('end');
        case LuxFlowUnknown(:final rawLine):
          lines.add(rawLine);
      }
    }

    lines.add('');
    return lines.join('\n');
  }

  static List<LuxFlowLintIssue> lint(LuxFlowScript script) {
    final issues = <LuxFlowLintIssue>[];

    final labels = <String>{};
    for (var i = 0; i < script.nodes.length; i++) {
      final n = script.nodes[i];
      if (n is LuxFlowLabel) {
        final name = n.name.trim();
        if (name.isEmpty) {
          issues.add(LuxFlowLintIssue(message: 'label 名称为空', nodeIndex: i));
        } else {
          labels.add(name);
        }
      }
    }

    final ifStack = <int>[];
    for (var i = 0; i < script.nodes.length; i++) {
      final n = script.nodes[i];
      if (n is LuxFlowIf) {
        ifStack.add(i);
      } else if (n is LuxFlowEndIf) {
        if (ifStack.isEmpty) {
          issues.add(LuxFlowLintIssue(message: 'endif 没有对应 if', nodeIndex: i));
        } else {
          ifStack.removeLast();
        }
      } else if (n is LuxFlowElse) {
        if (ifStack.isEmpty) {
          issues.add(LuxFlowLintIssue(message: 'else 没有对应 if', nodeIndex: i));
        }
      }
    }
    for (final idx in ifStack) {
      issues.add(LuxFlowLintIssue(message: 'if 没有对应 endif', nodeIndex: idx));
    }

    for (var i = 0; i < script.nodes.length; i++) {
      final n = script.nodes[i];
      if (n is LuxFlowJump) {
        final t = n.target.trim();
        if (t.isEmpty) {
          issues.add(LuxFlowLintIssue(message: 'jump 目标为空', nodeIndex: i));
        } else if (!_isSpecialTarget(t) && !labels.contains(t)) {
          issues.add(
            LuxFlowLintIssue(message: 'jump 目标 label 不存在：$t', nodeIndex: i),
          );
        }
      }

      if (n is LuxFlowChoice) {
        if (n.options.isEmpty) {
          issues.add(LuxFlowLintIssue(message: 'choice 没有选项', nodeIndex: i));
        }
        for (final opt in n.options) {
          final t = opt.target.trim();
          if (t.isEmpty) {
            issues.add(
              LuxFlowLintIssue(message: 'choice 选项目标为空', nodeIndex: i),
            );
          } else if (!_isSpecialTarget(t) && !labels.contains(t)) {
            issues.add(
              LuxFlowLintIssue(
                message: 'choice 选项目标 label 不存在：$t',
                nodeIndex: i,
              ),
            );
          }
        }
      }

      if (n is LuxFlowCall) {
        if (n.name.trim().isEmpty) {
          issues.add(LuxFlowLintIssue(message: 'call 动作名为空', nodeIndex: i));
        }
      }

      if (n is LuxFlowUnknown) {
        issues.add(
          LuxFlowLintIssue(message: '存在未知指令：${n.rawLine.trim()}', nodeIndex: i),
        );
      }
    }

    return issues;
  }

  static bool _isSpecialTarget(String t) {
    final x = t.toLowerCase();
    return x == 'continue' || x == 'end';
  }

  static bool _startsWithWord(String line, String word) {
    if (!line.toLowerCase().startsWith(word)) return false;
    if (line.length == word.length) return true;
    final next = line[word.length];
    return next == ' ' || next == '\t';
  }

  static String _parseTextToken(String token) {
    final t = token.trim();
    if (t.startsWith('@')) return t;
    if (t.length >= 2 && t.startsWith('"') && t.endsWith('"')) {
      return _unescape(t.substring(1, t.length - 1));
    }
    return t;
  }

  static String _formatText(String text) {
    final t = text.trim();
    if (t.startsWith('@')) return t;
    return '"${_escape(t)}"';
  }

  static String _escape(String s) => s
      .replaceAll('\\', '\\\\')
      .replaceAll('"', '\\"')
      .replaceAll('\n', '\\n')
      .replaceAll('\t', '\\t');

  static String _unescape(String s) => s
      .replaceAll('\\n', '\n')
      .replaceAll('\\t', '\t')
      .replaceAll('\\"', '"')
      .replaceAll('\\\\', '\\');

  static String _unquote(String token) {
    final t = token.trim();
    if (t.length >= 2 && t.startsWith('"') && t.endsWith('"')) {
      return _unescape(t.substring(1, t.length - 1));
    }
    return t;
  }

  static String _quoteIfNeeded(String s) {
    final t = s.trim();
    if (t.isEmpty) return '""';
    final ok = RegExp(r'^[^\s"]+$').hasMatch(t);
    return ok ? t : '"${_escape(t)}"';
  }

  static List<String> _tokenize(String line) {
    final tokens = <String>[];
    var i = 0;
    while (i < line.length) {
      while (i < line.length && _isWs(line.codeUnitAt(i))) {
        i++;
      }
      if (i >= line.length) break;

      if (line[i] == '"') {
        final start = i;
        i++;
        var escaped = false;
        while (i < line.length) {
          final c = line[i];
          i++;
          if (escaped) {
            escaped = false;
            continue;
          }
          if (c == r'\') {
            escaped = true;
            continue;
          }
          if (c == '"') break;
        }
        tokens.add(line.substring(start, i));
        continue;
      }

      var j = i;
      while (j < line.length && !_isWs(line.codeUnitAt(j))) {
        j++;
      }
      tokens.add(line.substring(i, j));
      i = j;
    }
    return tokens;
  }

  static bool _isWs(int codeUnit) =>
      codeUnit == 0x20 ||
      codeUnit == 0x09 ||
      codeUnit == 0x0a ||
      codeUnit == 0x0d;
}
