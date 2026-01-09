import 'package:file_picker/file_picker.dart';
import 'package:flutter/foundation.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../core/app_config/app_config_controller.dart';
import '../../core/dialogue/dialogue_file_io.dart';
import '../../core/workspace/workspace_service.dart';
import '../editor/editor_open_args.dart';

final workspaceRootProvider = FutureProvider.autoDispose
    .family<String, String?>((ref, external) {
      return WorkspaceService.resolveWorkspaceRoot(
        externalProjectPath: external,
      );
    });

final dialogueFilesProvider = FutureProvider.autoDispose
    .family<List<DialogueFileEntry>, String>((ref, workspaceRoot) {
      return DialogueFileIO.listDialogueFiles(workspaceRoot);
    });

class HomePage extends ConsumerWidget {
  const HomePage({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final cfgAsync = ref.watch(appConfigControllerProvider);
    final cfg = cfgAsync.maybeWhen(data: (v) => v, orElse: () => null);
    return Scaffold(
      appBar: AppBar(
        title: const Text('LuxDlgEd'),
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
            workspaceRootProvider(cfg.externalProjectPath),
          );
          return rootAsync.when(
            loading: () => const Center(child: CircularProgressIndicator()),
            error: (e, _) => Center(child: Text('工作区初始化失败：$e')),
            data: (workspaceRoot) {
              final filesAsync = ref.watch(
                dialogueFilesProvider(workspaceRoot),
              );
              return Column(
                children: [
                  _WorkspaceCard(
                    workspaceRoot: workspaceRoot,
                    externalProjectPath: cfg.externalProjectPath,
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
                    child: filesAsync.when(
                      loading: () =>
                          const Center(child: CircularProgressIndicator()),
                      error: (e, _) => Center(child: Text('读取对话列表失败：$e')),
                      data: (files) {
                        if (files.isEmpty) {
                          return const Center(
                            child: Text(
                              '暂无对话文件（Assets/Dialogue/*.luxdlg.json）',
                            ),
                          );
                        }
                        return ListView.separated(
                          itemCount: files.length,
                          separatorBuilder: (_, __) => const Divider(height: 1),
                          itemBuilder: (context, index) {
                            final f = files[index];
                            return ListTile(
                              title: Text(f.fileName),
                              subtitle: Text(f.filePath),
                              trailing: const Icon(Icons.chevron_right),
                              onTap: () => context.push(
                                '/editor',
                                extra: EditorOpenArgs(
                                  workspaceRoot: workspaceRoot,
                                  filePath: f.filePath,
                                ),
                              ),
                            );
                          },
                        );
                      },
                    ),
                  ),
                ],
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
                  workspaceRootProvider(cfg.externalProjectPath),
                );
                return rootAsync.when(
                  loading: () => const SizedBox.shrink(),
                  error: (_, __) => const SizedBox.shrink(),
                  data: (workspaceRoot) {
                    return FloatingActionButton.extended(
                      onPressed: () => context.push(
                        '/editor',
                        extra: EditorOpenArgs(workspaceRoot: workspaceRoot),
                      ),
                      label: const Text('新建对话'),
                      icon: const Icon(Icons.add),
                    );
                  },
                );
              },
            ),
    );
  }
}

class _WorkspaceCard extends StatelessWidget {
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
  Widget build(BuildContext context) {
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
