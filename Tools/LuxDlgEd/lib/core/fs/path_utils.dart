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
