import 'dialogue_command.dart';

class DialogueDocument {
  const DialogueDocument({
    required this.schema,
    required this.version,
    required this.title,
    required this.commands,
  });

  final String schema;
  final int version;
  final String title;
  final List<DialogueCommand> commands;

  DialogueDocument copyWith({String? title, List<DialogueCommand>? commands}) {
    return DialogueDocument(
      schema: schema,
      version: version,
      title: title ?? this.title,
      commands: commands ?? this.commands,
    );
  }

  Map<String, Object?> toJson() => {
    'schema': schema,
    'version': version,
    'title': title,
    'commands': commands.map((c) => c.toJson()).toList(),
  };

  static DialogueDocument empty() {
    return const DialogueDocument(
      schema: 'luxcinder.dialogue',
      version: 1,
      title: '新对话',
      commands: [],
    );
  }

  static DialogueDocument fromJson(Map<String, Object?> json) {
    final rawCmds = json['commands'];
    final cmds = <DialogueCommand>[];
    if (rawCmds is List) {
      for (final item in rawCmds) {
        if (item is Map) {
          cmds.add(DialogueCommand.fromJson(item.cast<String, Object?>()));
        }
      }
    }

    return DialogueDocument(
      schema: (json['schema'] as String?) ?? 'luxcinder.dialogue',
      version: (json['version'] as int?) ?? 1,
      title: (json['title'] as String?) ?? '未命名对话',
      commands: cmds,
    );
  }
}
