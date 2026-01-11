class FlowBindingFile {
  const FlowBindingFile({
    required this.version,
    required this.target,
    required this.bindings,
  });

  final int version;
  final FlowTarget target;
  final List<FlowBinding> bindings;

  FlowBindingFile copyWith({
    int? version,
    FlowTarget? target,
    List<FlowBinding>? bindings,
  }) {
    return FlowBindingFile(
      version: version ?? this.version,
      target: target ?? this.target,
      bindings: bindings ?? this.bindings,
    );
  }

  Map<String, Object?> toJson() => {
    'version': version,
    'target': target.toJson(),
    'bindings': bindings.map((b) => b.toJson()).toList(),
  };

  static FlowBindingFile emptyNpc(String npcId) {
    return FlowBindingFile(
      version: 1,
      target: FlowTarget(type: 'npc', id: npcId),
      bindings: const [],
    );
  }

  static FlowBindingFile fromJson(Map<String, Object?> json) {
    final version = (json['version'] as int?) ?? 1;
    final rawTarget = json['target'];
    final target = rawTarget is Map
        ? FlowTarget.fromJson(rawTarget.cast<String, Object?>())
        : const FlowTarget(type: '', id: '');

    final rawBindings = json['bindings'];
    final bindings = <FlowBinding>[];
    if (rawBindings is List) {
      for (final item in rawBindings) {
        if (item is Map) {
          bindings.add(FlowBinding.fromJson(item.cast<String, Object?>()));
        }
      }
    }

    return FlowBindingFile(
      version: version,
      target: target,
      bindings: bindings,
    );
  }
}

class FlowTarget {
  const FlowTarget({required this.type, required this.id});

  final String type;
  final String id;

  Map<String, Object?> toJson() => {'type': type, 'id': id};

  static FlowTarget fromJson(Map<String, Object?> json) {
    return FlowTarget(
      type: (json['type'] as String?) ?? '',
      id: (json['id'] as String?) ?? '',
    );
  }
}

class FlowBinding {
  const FlowBinding({
    required this.id,
    required this.trigger,
    required this.entry,
    required this.presenter,
    required this.priority,
    this.when,
  });

  final String id;
  final FlowTrigger trigger;
  final FlowEntry entry;
  final FlowPresenter presenter;
  final int priority;
  final String? when;

  FlowBinding copyWith({
    String? id,
    FlowTrigger? trigger,
    FlowEntry? entry,
    FlowPresenter? presenter,
    int? priority,
    String? when,
  }) {
    return FlowBinding(
      id: id ?? this.id,
      trigger: trigger ?? this.trigger,
      entry: entry ?? this.entry,
      presenter: presenter ?? this.presenter,
      priority: priority ?? this.priority,
      when: when ?? this.when,
    );
  }

  Map<String, Object?> toJson() => {
    'id': id,
    'trigger': trigger.toJson(),
    'entry': entry.toJson(),
    'presenter': presenter.toJson(),
    'priority': priority,
    if (when != null) 'when': when,
  };

  static FlowBinding fromJson(Map<String, Object?> json) {
    final rawTrigger = json['trigger'];
    final rawEntry = json['entry'];
    final rawPresenter = json['presenter'];
    return FlowBinding(
      id: (json['id'] as String?) ?? '',
      trigger: rawTrigger is Map
          ? FlowTrigger.fromJson(rawTrigger.cast<String, Object?>())
          : const FlowTrigger(type: ''),
      entry: rawEntry is Map
          ? FlowEntry.fromJson(rawEntry.cast<String, Object?>())
          : const FlowEntry(script: '', label: 'start'),
      presenter: rawPresenter is Map
          ? FlowPresenter.fromJson(rawPresenter.cast<String, Object?>())
          : const FlowPresenter(type: '', defaultPortrait: null),
      priority: (json['priority'] as int?) ?? 0,
      when: (json['when'] as String?),
    );
  }
}

class FlowTrigger {
  const FlowTrigger({required this.type});

  final String type;

  Map<String, Object?> toJson() => {'type': type};

  static FlowTrigger fromJson(Map<String, Object?> json) {
    return FlowTrigger(type: (json['type'] as String?) ?? '');
  }
}

class FlowEntry {
  const FlowEntry({required this.script, required this.label});

  final String script;
  final String label;

  FlowEntry copyWith({String? script, String? label}) {
    return FlowEntry(script: script ?? this.script, label: label ?? this.label);
  }

  Map<String, Object?> toJson() => {'script': script, 'label': label};

  static FlowEntry fromJson(Map<String, Object?> json) {
    return FlowEntry(
      script: (json['script'] as String?) ?? '',
      label: (json['label'] as String?) ?? 'start',
    );
  }
}

class FlowPresenter {
  const FlowPresenter({required this.type, required this.defaultPortrait});

  final String type;
  final String? defaultPortrait;

  FlowPresenter copyWith({String? type, String? defaultPortrait}) {
    return FlowPresenter(
      type: type ?? this.type,
      defaultPortrait: defaultPortrait ?? this.defaultPortrait,
    );
  }

  Map<String, Object?> toJson() => {
    'type': type,
    if (defaultPortrait != null) 'defaultPortrait': defaultPortrait,
  };

  static FlowPresenter fromJson(Map<String, Object?> json) {
    return FlowPresenter(
      type: (json['type'] as String?) ?? '',
      defaultPortrait: (json['defaultPortrait'] as String?),
    );
  }
}
