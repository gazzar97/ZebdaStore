// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'image_urls.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

ImageUrls _$ImageUrlsFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const ['id', 'thumbUrl', 'mediumUrl', 'largeUrl'],
    disallowNullValues: const ['id', 'thumbUrl', 'mediumUrl', 'largeUrl'],
  );
  return ImageUrls(
    id: json['id'] as String,
    thumbUrl: json['thumbUrl'] as String,
    mediumUrl: json['mediumUrl'] as String,
    largeUrl: json['largeUrl'] as String,
    additionalProperties:
        ImageUrls._extras(json, 'additionalProperties') == null
        ? const {}
        : ImageUrls._readExtras(
            ImageUrls._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$ImageUrlsToJson(ImageUrls instance) => <String, dynamic>{
  'id': instance.id,
  'thumbUrl': instance.thumbUrl,
  'mediumUrl': instance.mediumUrl,
  'largeUrl': instance.largeUrl,
};
