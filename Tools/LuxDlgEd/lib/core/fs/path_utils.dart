import 'dart:io';

String joinPath(String a, String b) {
  final sep = Platform.pathSeparator;
  if (a.isEmpty) return b;
  if (b.isEmpty) return a;
  if (a.endsWith(sep)) return '$a$b';
  return '$a$sep$b';
}

String joinAll(String root, List<String> parts) {
  var acc = root;
  for (final p in parts) {
    acc = joinPath(acc, p);
  }
  return acc;
}

String basename(String path) {
  if (path.isEmpty) return path;
  final normalized = path.replaceAll('\\', '/');
  final idx = normalized.lastIndexOf('/');
  return idx >= 0 ? normalized.substring(idx + 1) : normalized;
}

String dirname(String path) {
  if (path.isEmpty) return path;
  final normalized = path.replaceAll('\\', '/');
  final idx = normalized.lastIndexOf('/');
  if (idx < 0) return '';
  if (idx == 0) return normalized.substring(0, 1);
  return normalized.substring(0, idx).replaceAll('/', Platform.pathSeparator);
}

String stem(String fileName) {
  final base = basename(fileName);
  final idx = base.lastIndexOf('.');
  return idx > 0 ? base.substring(0, idx) : base;
}
