// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'me_response.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

MeResponse _$MeResponseFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const [
      'id',
      'phone',
      'fullName',
      'email',
      'profileComplete',
      'passwordSet',
      'rewards',
      'createdAt',
    ],
    disallowNullValues: const [
      'id',
      'phone',
      'profileComplete',
      'passwordSet',
      'rewards',
      'createdAt',
    ],
  );
  return MeResponse(
    id: json['id'] as String,
    phone: json['phone'] as String,
    fullName: json['fullName'] as String?,
    email: json['email'] as String?,
    profileComplete: json['profileComplete'] as bool,
    passwordSet: json['passwordSet'] as bool,
    rewards: MeRewards.fromJson(json['rewards'] as Map<String, dynamic>),
    createdAt: MeResponse._read_createdAt(json['createdAt']),
    additionalProperties:
        MeResponse._extras(json, 'additionalProperties') == null
        ? const {}
        : MeResponse._readExtras(
            MeResponse._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$MeResponseToJson(MeResponse instance) =>
    <String, dynamic>{
      'id': instance.id,
      'phone': instance.phone,
      'fullName': instance.fullName,
      'email': instance.email,
      'profileComplete': instance.profileComplete,
      'passwordSet': instance.passwordSet,
      'rewards': instance.rewards.toJson(),
      'createdAt': ?MeResponse._write_createdAt(instance.createdAt),
    };
