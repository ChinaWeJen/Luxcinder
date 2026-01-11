abstract class DialogueCommand {
  const DialogueCommand();

  String get type;

  Map<String, Object?> toJson();

  static DialogueCommand fromJson(Map<String, Object?> json) {
    final type = json['type'];
    if (type == 'say') return SayCommand.fromJson(json);
    if (type == 'call') return CallCommand.fromJson(json);
    return UnknownCommand(json: json);
  }
}

class SayCommand extends DialogueCommand {
  const SayCommand({required this.speaker, required this.text});

  final String speaker;
  final String text;

  @override
  String get type => 'say';

  SayCommand copyWith({String? speaker, String? text}) {
    return SayCommand(
      speaker: speaker ?? this.speaker,
      text: text ?? this.text,
    );
  }

  @override
  Map<String, Object?> toJson() => {
    'type': type,
    'speaker': speaker,
    'text': text,
  };

  static SayCommand fromJson(Map<String, Object?> json) {
    return SayCommand(
      speaker: (json['speaker'] as String?) ?? '',
      text: (json['text'] as String?) ?? '',
    );
  }
}

class CallCommand extends DialogueCommand {
  const CallCommand({required this.target, this.args = const {}});

  final String target;
  final Map<String, Object?> args;

  @override
  String get type => 'call';

  CallCommand copyWith({String? target, Map<String, Object?>? args}) {
    return CallCommand(target: target ?? this.target, args: args ?? this.args);
  }

  @override
  Map<String, Object?> toJson() => {
    'type': type,
    'target': target,
    'args': args,
  };

  static CallCommand fromJson(Map<String, Object?> json) {
    final rawArgs = json['args'];
    return CallCommand(
      target: (json['target'] as String?) ?? '',
      args: rawArgs is Map ? rawArgs.cast<String, Object?>() : const {},
    );
  }
}

class UnknownCommand extends DialogueCommand {
  const UnknownCommand({required this.json});

  final Map<String, Object?> json;

  @override
  String get type => (json['type'] as String?) ?? 'unknown';

  @override
  Map<String, Object?> toJson() => json;
}
