// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'login_options_response.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

LoginOptionsResponse _$LoginOptionsResponseFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const ['passwordSet'],
    disallowNullValues: const ['passwordSet'],
  );
  return LoginOptionsResponse(
    passwordSet: json['passwordSet'] as bool,
    additionalProperties:
        LoginOptionsResponse._extras(json, 'additionalProperties') == null
        ? const {}
        : LoginOptionsResponse._readExtras(
            LoginOptionsResponse._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$LoginOptionsResponseToJson(
  LoginOptionsResponse instance,
) => <String, dynamic>{'passwordSet': instance.passwordSet};
