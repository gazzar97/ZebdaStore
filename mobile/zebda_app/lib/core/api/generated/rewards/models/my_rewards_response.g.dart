// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'my_rewards_response.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

MyRewardsResponse _$MyRewardsResponseFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const ['available', 'pending', 'expiringSoon'],
    disallowNullValues: const ['available', 'pending', 'expiringSoon'],
  );
  return MyRewardsResponse(
    available: MyRewardsResponse._read_available(json['available']),
    pending: MyRewardsResponse._read_pending(json['pending']),
    expiringSoon: (json['expiringSoon'] as List<dynamic>)
        .map((e) => ExpiringCredit.fromJson(e as Map<String, dynamic>))
        .toList(),
    additionalProperties:
        MyRewardsResponse._extras(json, 'additionalProperties') == null
        ? const {}
        : MyRewardsResponse._readExtras(
            MyRewardsResponse._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$MyRewardsResponseToJson(MyRewardsResponse instance) =>
    <String, dynamic>{
      'available': ?MyRewardsResponse._write_available(instance.available),
      'pending': ?MyRewardsResponse._write_pending(instance.pending),
      'expiringSoon': instance.expiringSoon.map((e) => e.toJson()).toList(),
    };
