import 'package:flutter/material.dart';

class SettingsPage extends StatelessWidget {
  const SettingsPage({super.key});

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(title: const Text('设置')),
      body: ListView(
        padding: const EdgeInsets.all(12),
        children: const [
          Card(
            child: ListTile(
              title: Text('GitHub 同步（PR）'),
              subtitle: Text('骨架阶段：先占位。后续会加入登录/选择仓库/一键推送并开 PR。'),
            ),
          ),
          Card(
            child: ListTile(
              title: Text('对话格式'),
              subtitle: Text(
                '当前使用 JSON：Assets/Dialogue/*.luxdlg.json（schema=luxcinder.dialogue）。',
              ),
            ),
          ),
        ],
      ),
    );
  }
}
