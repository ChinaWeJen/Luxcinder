import 'dart:ui' as ui;

import 'package:flutter/foundation.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import 'app/app.dart';

void main() {
  WidgetsFlutterBinding.ensureInitialized();
  if (!kIsWeb) {
    ui.DartPluginRegistrant.ensureInitialized();
  }
  runApp(const ProviderScope(child: LuxDlgEdApp()));
}
