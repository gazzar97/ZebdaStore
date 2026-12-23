// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'me_rewards.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

MeRewards _$MeRewardsFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const ['available', 'pending'],
    disallowNullValues: const ['available', 'pending'],
  );
  return MeRewards(
    available: MeRewards._read_available(json['available']),
    pending: MeRewards._read_pending(json['pending']),
    additionalProperties:
        MeRewards._extras(json, 'additionalProperties') == null
        ? const {}
        : MeRewards._readExtras(
            MeRewards._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$MeRewardsToJson(MeRewards instance) => <String, dynamic>{
  'available': ?MeRewards._write_available(instance.available),
  'pending': ?MeRewards._write_pending(instance.pending),
};
