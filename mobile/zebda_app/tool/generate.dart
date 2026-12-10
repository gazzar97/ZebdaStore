// Regenerates all committed generated Dart code (D-029), in order:
//   1. API client from ../../src/Zebda.ApiClient/openapi/v1.json (swagger_parser)
//   2. *.g.dart / *.freezed.dart (build_runner: retrofit, freezed, json, riverpod)
//   3. lib/l10n/gen/ from lib/l10n/app_ar.arb (flutter gen-l10n)
//   4. dart format
// Run from mobile/zebda_app: `dart run tool/generate.dart`. Exits non-zero on
// the first failing step. Works from PowerShell, cmd and Git Bash.
import 'dart:io';

Future<void> main() async {
  final projectDir = File.fromUri(Platform.script).parent.parent.path;
  const steps = <(String, List<String>)>[
    ('dart', ['run', 'swagger_parser']),
    // build_runner 2.10+ always deletes conflicting outputs (the old
    // --delete-conflicting-outputs flag was removed).
    ('dart', ['run', 'build_runner', 'build']),
    ('flutter', ['gen-l10n']),
    ('dart', ['format', 'lib', 'test', 'tool']),
  ];

  for (final (executable, arguments) in steps) {
    stdout.writeln('> $executable ${arguments.join(' ')}');
    final process = await Process.start(
      executable,
      arguments,
      workingDirectory: projectDir,
      mode: ProcessStartMode.inheritStdio,
      runInShell: true,
    );
    final code = await process.exitCode;
    if (code != 0) {
      stderr.writeln(
        'Step failed (exit $code): $executable ${arguments.join(' ')}',
      );
      exit(code);
    }
  }
  stdout.writeln('Generation complete.');
}
