// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'category_response.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

CategoryResponse _$CategoryResponseFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const [
      'id',
      'parentId',
      'name',
      'slug',
      'imageUrl',
      'sortOrder',
      'depth',
    ],
    disallowNullValues: const ['id', 'name', 'sortOrder', 'depth'],
  );
  return CategoryResponse(
    id: json['id'] as String,
    parentId: json['parentId'] as String?,
    name: json['name'] as String,
    slug: json['slug'] as String?,
    imageUrl: json['imageUrl'] as String?,
    sortOrder: CategoryResponse._read_sortOrder(json['sortOrder']),
    depth: CategoryResponse._read_depth(json['depth']),
    additionalProperties:
        CategoryResponse._extras(json, 'additionalProperties') == null
        ? const {}
        : CategoryResponse._readExtras(
            CategoryResponse._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$CategoryResponseToJson(CategoryResponse instance) =>
    <String, dynamic>{
      'id': instance.id,
      'parentId': instance.parentId,
      'name': instance.name,
      'slug': instance.slug,
      'imageUrl': instance.imageUrl,
      'sortOrder': ?CategoryResponse._write_sortOrder(instance.sortOrder),
      'depth': ?CategoryResponse._write_depth(instance.depth),
    };
