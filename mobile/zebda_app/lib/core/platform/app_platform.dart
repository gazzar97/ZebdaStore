import 'package:flutter/foundation.dart';
import 'package:riverpod_annotation/riverpod_annotation.dart';

part 'app_platform.g.dart';

/// Platform reported to the API on OTP verify (`DevicePlatform`).
enum AppPlatform { android, ios }

/// `iOS` on iOS, `Android` otherwise (including the Windows dev build).
AppPlatform appPlatformFor(TargetPlatform target) =>
    target == TargetPlatform.iOS ? AppPlatform.ios : AppPlatform.android;

@Riverpod(keepAlive: true)
AppPlatform appPlatform(Ref ref) => appPlatformFor(defaultTargetPlatform);
