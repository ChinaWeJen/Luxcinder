import 'package:file_picker/file_picker.dart';
import 'package:flutter/foundation.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../core/app_config/app_config_controller.dart';
import '../../core/flow/flow_asset_io.dart';
import '../../core/workspace/workspace_service.dart';
import 'binding/flow_binding_open_args.dart';
import 'script/flow_script_open_args.dart';

final flowWorkspaceRootProvider = FutureProvider.autoDispose
    .family<String, String?>((ref, external) {
      return WorkspaceService.resolveWorkspaceRoot(
        externalProjectPath: external,
      );
    });

final flowScriptsProvider = FutureProvider.autoDispose
    .family<List<FlowFileEntry>, String>(
      (ref, workspaceRoot) => FlowAssetIO.listScripts(workspaceRoot),
    );

final flowNpcBindingsProvider = FutureProvider.autoDispose
    .family<List<FlowFileEntry>, String>(
      (ref, workspaceRoot) => FlowAssetIO.listNpcBindings(workspaceRoot),
    );

class FlowHomePage extends ConsumerWidget {
  const FlowHomePage({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final cfgAsync = ref.watch(appConfigControllerProvider);
    final cfg = cfgAsync.maybeWhen(data: (v) => v, orElse: () => null);
    return Scaffold(
      appBar: AppBar(
        title: const Text('Lux Flow Editor'),
        actions: [
          IconButton(
            tooltip: '设置',
            onPressed: () => context.push('/settings'),
            icon: const Icon(Icons.settings),
          ),
        ],
      ),
      body: cfgAsync.when(
        loading: () => const Center(child: CircularProgressIndicator()),
        error: (e, _) => Center(child: Text('配置加载失败：$e')),
        data: (cfg) {
          final rootAsync = ref.watch(
            flowWorkspaceRootProvider(cfg.externalProjectPath),
          );
          return rootAsync.when(
            loading: () => const Center(child: CircularProgressIndicator()),
            error: (e, _) => Center(child: Text('工作区初始化失败：$e')),
            data: (workspaceRoot) {
              return _Body(
                workspaceRoot: workspaceRoot,
                externalProjectPath: cfg.externalProjectPath,
              );
            },
          );
        },
      ),
      floatingActionButton: cfg == null
          ? null
          : Consumer(
              builder: (context, ref, _) {
                final rootAsync = ref.watch(
                  flowWorkspaceRootProvider(cfg.externalProjectPath),
                );
                return rootAsync.when(
                  loading: () => const SizedBox.shrink(),
                  error: (_, __) => const SizedBox.shrink(),
                  data: (workspaceRoot) {
                    return FloatingActionButton.extended(
                      onPressed: () => _showCreateMenu(context, workspaceRoot),
                      label: const Text('新建'),
                      icon: const Icon(Icons.add),
                    );
                  },
                );
              },
            ),
    );
  }

  void _showCreateMenu(BuildContext context, String workspaceRoot) {
    final rootContext = context;
    showModalBottomSheet<void>(
      context: rootContext,
      showDragHandle: true,
      builder: (sheetContext) {
        return SafeArea(
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              ListTile(
                leading: const Icon(Icons.description_outlined),
                title: const Text('新建脚本'),
                subtitle: const Text('Assets/Flow/Scripts/*.luxflow'),
                onTap: () {
                  Navigator.of(sheetContext).pop();
                  rootContext.push(
                    '/flow/script',
                    extra: FlowScriptOpenArgs(
                      workspaceRoot: workspaceRoot,
                      filePath: null,
                    ),
                  );
                },
              ),
              ListTile(
                leading: const Icon(Icons.link),
                title: const Text('新建 NPC 绑定'),
                subtitle: const Text('Assets/Flow/Bindings/NPC/<NpcId>.json'),
                onTap: () async {
                  Navigator.of(sheetContext).pop();
                  final npcId = await _askNpcId(rootContext);
                  if (!rootContext.mounted) return;
                  if (npcId == null) return;
                  final path = FlowAssetIO.resolveNpcBindingPath(
                    workspaceRoot: workspaceRoot,
                    npcId: npcId,
                  );
                  // Create empty file on demand by opening editor (save will write).
                  rootContext.push(
                    '/flow/binding/npc',
                    extra: FlowBindingOpenArgs(
                      workspaceRoot: workspaceRoot,
                      filePath: path,
                    ),
                  );
                },
              ),
            ],
          ),
        );
      },
    );
  }

  Future<String?> _askNpcId(BuildContext context) async {
    final controller = TextEditingController(text: 'Siay');
    final result = await showDialog<String>(
      context: context,
      builder: (context) {
        return AlertDialog(
          title: const Text('NPC Id'),
          content: TextField(
            controller: controller,
            decoration: const InputDecoration(labelText: '例如：Siay'),
            autofocus: true,
          ),
          actions: [
            TextButton(
              onPressed: () => Navigator.of(context).pop(),
              child: const Text('取消'),
            ),
            FilledButton(
              onPressed: () => Navigator.of(context).pop(controller.text),
              child: const Text('确定'),
            ),
          ],
        );
      },
    );
    final id = result?.trim();
    if (id == null || id.isEmpty) return null;
    return id;
  }
}

class _Body extends ConsumerWidget {
  const _Body({required this.workspaceRoot, required this.externalProjectPath});

  final String workspaceRoot;
  final String? externalProjectPath;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final scriptsAsync = ref.watch(flowScriptsProvider(workspaceRoot));
    final bindingsAsync = ref.watch(flowNpcBindingsProvider(workspaceRoot));

    return Column(
      children: [
        _WorkspaceCard(
          workspaceRoot: workspaceRoot,
          externalProjectPath: externalProjectPath,
          isWeb: kIsWeb,
          onPickExternal: () async {
            final picked = await FilePicker.platform.getDirectoryPath(
              dialogTitle: '选择 Luxcinder 仓库根目录（含 Assets/）',
            );
            if (picked == null) return;
            await ref
                .read(appConfigControllerProvider.notifier)
                .setExternalProjectPath(picked);
          },
          onUseInternal: () async {
            await ref
                .read(appConfigControllerProvider.notifier)
                .clearExternalProjectPath();
          },
        ),
        Expanded(
          child: ListView(
            children: [
              const _SectionHeader(title: 'NPC 绑定'),
              bindingsAsync.when(
                loading: () => const _LoadingTile(),
                error: (e, _) => ListTile(title: Text('读取绑定失败：$e')),
                data: (files) {
                  if (files.isEmpty) {
                    return const ListTile(
                      title: Text('暂无 NPC 绑定（Assets/Flow/Bindings/NPC/*.json）'),
                    );
                  }
                  return Column(
                    children: [
                      for (final f in files)
                        ListTile(
                          title: Text(f.fileName),
                          subtitle: Text(f.filePath),
                          trailing: const Icon(Icons.chevron_right),
                          onTap: () => context.push(
                            '/flow/binding/npc',
                            extra: FlowBindingOpenArgs(
                              workspaceRoot: workspaceRoot,
                              filePath: f.filePath,
                            ),
                          ),
                        ),
                    ],
                  );
                },
              ),
              const Divider(height: 24),
              const _SectionHeader(title: '脚本'),
              scriptsAsync.when(
                loading: () => const _LoadingTile(),
                error: (e, _) => ListTile(title: Text('读取脚本失败：$e')),
                data: (files) {
                  if (files.isEmpty) {
                    return const ListTile(
                      title: Text('暂无脚本（Assets/Flow/Scripts/**/*.luxflow）'),
                    );
                  }
                  return Column(
                    children: [
                      for (final f in files)
                        ListTile(
                          title: Text(f.fileName),
                          subtitle: Text(f.filePath),
                          trailing: const Icon(Icons.chevron_right),
                          onTap: () => context.push(
                            '/flow/script',
                            extra: FlowScriptOpenArgs(
                              workspaceRoot: workspaceRoot,
                              filePath: f.filePath,
                            ),
                          ),
                        ),
                    ],
                  );
                },
              ),
              const SizedBox(height: 80),
            ],
          ),
        ),
      ],
    );
  }
}

class _SectionHeader extends StatelessWidget {
  const _SectionHeader({required this.title});

  final String title;

  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: const EdgeInsets.fromLTRB(16, 12, 16, 4),
      child: Text(title, style: Theme.of(context).textTheme.titleMedium),
    );
  }
}

class _LoadingTile extends StatelessWidget {
  const _LoadingTile();

  @override
  Widget build(BuildContext context) {
    return const ListTile(
      title: Text('加载中...'),
      trailing: SizedBox.square(
        dimension: 18,
        child: CircularProgressIndicator(strokeWidth: 2),
      ),
    );
  }
}

class _WorkspaceCard extends ConsumerWidget {
  const _WorkspaceCard({
    required this.workspaceRoot,
    required this.externalProjectPath,
    required this.isWeb,
    required this.onPickExternal,
    required this.onUseInternal,
  });

  final String workspaceRoot;
  final String? externalProjectPath;
  final bool isWeb;
  final VoidCallback onPickExternal;
  final VoidCallback onUseInternal;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final mode = externalProjectPath == null ? '内部工作区' : '仓库目录';
    return Card(
      margin: const EdgeInsets.all(12),
      child: Padding(
        padding: const EdgeInsets.all(12),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Text('工作区：$mode', style: Theme.of(context).textTheme.titleMedium),
            const SizedBox(height: 8),
            Text(workspaceRoot, style: Theme.of(context).textTheme.bodySmall),
            if (isWeb) ...[
              const SizedBox(height: 8),
              Text(
                'Web 模式下无法选择本机目录；仅支持浏览器本地草稿存储。',
                style: Theme.of(context).textTheme.bodySmall,
              ),
            ],
            const SizedBox(height: 12),
            Wrap(
              spacing: 8,
              runSpacing: 8,
              children: [
                FilledButton.icon(
                  onPressed: isWeb ? null : onPickExternal,
                  icon: const Icon(Icons.folder_open),
                  label: const Text('选择仓库目录'),
                ),
                OutlinedButton.icon(
                  onPressed: externalProjectPath == null ? null : onUseInternal,
                  icon: const Icon(Icons.phone_iphone),
                  label: const Text('使用内部工作区'),
                ),
              ],
            ),
          ],
        ),
      ),
    );
  }
}
