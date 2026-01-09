sealed class LuxFlowNode {
  const LuxFlowNode();

  String get type;
}

class LuxFlowComment extends LuxFlowNode {
  const LuxFlowComment(this.text);

  final String text;

  @override
  String get type => 'comment';
}

class LuxFlowLabel extends LuxFlowNode {
  const LuxFlowLabel(this.name);

  final String name;

  @override
  String get type => 'label';
}

class LuxFlowSay extends LuxFlowNode {
  const LuxFlowSay({required this.text, this.speaker});

  final String text;
  final String? speaker;

  @override
  String get type => 'say';

  LuxFlowSay copyWith({String? text, String? speaker}) {
    return LuxFlowSay(
      text: text ?? this.text,
      speaker: speaker ?? this.speaker,
    );
  }
}

class LuxFlowCall extends LuxFlowNode {
  const LuxFlowCall({required this.name, this.args = const []});

  final String name;
  final List<String> args;

  @override
  String get type => 'call';

  LuxFlowCall copyWith({String? name, List<String>? args}) {
    return LuxFlowCall(name: name ?? this.name, args: args ?? this.args);
  }
}

class LuxFlowJump extends LuxFlowNode {
  const LuxFlowJump(this.target);

  final String target;

  @override
  String get type => 'jump';
}

class LuxFlowSet extends LuxFlowNode {
  const LuxFlowSet({required this.name, required this.value});

  final String name;
  final String value;

  @override
  String get type => 'set';
}

class LuxFlowIf extends LuxFlowNode {
  const LuxFlowIf(this.condition);

  final String condition;

  @override
  String get type => 'if';
}

class LuxFlowElse extends LuxFlowNode {
  const LuxFlowElse();

  @override
  String get type => 'else';
}

class LuxFlowEndIf extends LuxFlowNode {
  const LuxFlowEndIf();

  @override
  String get type => 'endif';
}

class LuxFlowChoice extends LuxFlowNode {
  const LuxFlowChoice({required this.options});

  final List<LuxFlowChoiceOption> options;

  @override
  String get type => 'choice';

  LuxFlowChoice copyWith({List<LuxFlowChoiceOption>? options}) {
    return LuxFlowChoice(options: options ?? this.options);
  }
}

class LuxFlowChoiceOption {
  const LuxFlowChoiceOption({required this.text, required this.target});

  final String text;
  final String target;

  LuxFlowChoiceOption copyWith({String? text, String? target}) {
    return LuxFlowChoiceOption(
      text: text ?? this.text,
      target: target ?? this.target,
    );
  }
}

class LuxFlowEnd extends LuxFlowNode {
  const LuxFlowEnd();

  @override
  String get type => 'end';
}

class LuxFlowUnknown extends LuxFlowNode {
  const LuxFlowUnknown(this.rawLine);

  final String rawLine;

  @override
  String get type => 'unknown';
}

class LuxFlowScript {
  const LuxFlowScript({required this.nodes});

  final List<LuxFlowNode> nodes;

  LuxFlowScript copyWith({List<LuxFlowNode>? nodes}) {
    return LuxFlowScript(nodes: nodes ?? this.nodes);
  }
}
