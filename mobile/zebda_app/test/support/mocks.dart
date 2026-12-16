import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/core/platform/app_platform.dart';
import 'package:zebda_app/features/auth/domain/auth_repository.dart';
import 'package:zebda_app/features/profile/domain/profile.dart';
import 'package:zebda_app/features/server_status/domain/server_status.dart';

class MockAuthRepository extends Mock implements AuthRepository {}

class MockProfileRepository extends Mock implements ProfileRepository {}

class MockServerStatusRepository extends Mock
    implements ServerStatusRepository {}

/// Registers fallback values for `any()` matchers on the repositories.
void registerFallbacks() {
  registerFallbackValue(AppPlatform.android);
  registerFallbackValue(testDraft());
}

Me testMe({
  String id = 'c-1',
  String phone = '+201001234567',
  String? fullName = 'أحمد علي',
  String? email,
  bool? profileComplete,
  bool passwordSet = true,
}) => Me(
  id: id,
  phone: phone,
  fullName: fullName,
  email: email,
  profileComplete: profileComplete ?? fullName != null,
  passwordSet: passwordSet,
  createdAtUtc: DateTime.utc(2026, 12, 10, 14, 3),
);

OtpChallenge testChallenge({int resendAfterSeconds = 60}) => OtpChallenge(
  challengeId: 'ch-1',
  maskedPhone: '+20 100 ••• 4567',
  expiresInSeconds: 300,
  resendAfterSeconds: resendAfterSeconds,
);

AuthSession testSession({
  bool profileComplete = false,
  String? fullName,
  String access = 'access-1',
  String refresh = 'refresh-1',
  bool passwordSet = true,
  bool? isNew,
}) => AuthSession(
  accessToken: access,
  accessTokenExpiresAtUtc: DateTime.utc(2026, 12, 10, 14, 18),
  refreshToken: refresh,
  refreshTokenExpiresAtUtc: DateTime.utc(2027, 1, 9, 14, 3),
  customer: SessionCustomer(
    id: 'c-1',
    fullName: fullName,
    profileComplete: profileComplete,
    isNew: isNew ?? !profileComplete,
    passwordSet: passwordSet,
  ),
);

Address testAddress({
  String id = 'a-1',
  String label = 'البيت',
  bool isDefault = true,
  String? building = '12',
}) => Address(
  id: id,
  label: label,
  governorate: 'القاهرة',
  cityArea: 'مدينة نصر',
  street: 'شارع عباس العقاد',
  building: building,
  isDefault: isDefault,
  createdAtUtc: DateTime.utc(2026, 12, 10),
  updatedAtUtc: DateTime.utc(2026, 12, 10),
);

AddressDraft testDraft() => const AddressDraft(
  label: 'x',
  governorate: 'x',
  cityArea: 'x',
  street: 'x',
);
