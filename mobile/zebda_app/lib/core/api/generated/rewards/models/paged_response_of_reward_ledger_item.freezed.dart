// GENERATED CODE - DO NOT MODIFY BY HAND
// coverage:ignore-file
// ignore_for_file: type=lint, type=warning, deprecated_member_use, deprecated_member_use_from_same_package
// ignore_for_file: unused_element, deprecated_member_use, deprecated_member_use_from_same_package, use_function_type_syntax_for_parameters, unnecessary_const, avoid_init_to_null, invalid_override_different_default_values_named, prefer_expression_function_bodies, annotate_overrides, invalid_annotation_target, unnecessary_question_mark

part of 'paged_response_of_reward_ledger_item.dart';

// **************************************************************************
// FreezedGenerator
// **************************************************************************

// GENERATED CODE - DO NOT MODIFY BY HAND
// dart format off
T _$identity<T>(T value) => value;
/// @nodoc
mixin _$PagedResponseOfRewardLedgerItem {


/// Create a copy of PagedResponseOfRewardLedgerItem
/// with the given fields replaced by the non-null parameter values.
@JsonKey(includeFromJson: false, includeToJson: false)
@pragma('vm:prefer-inline')
$PagedResponseOfRewardLedgerItemCopyWith<PagedResponseOfRewardLedgerItem> get copyWith => _$PagedResponseOfRewardLedgerItemCopyWithImpl<PagedResponseOfRewardLedgerItem>(this as PagedResponseOfRewardLedgerItem, _$identity);



@override
bool operator ==(Object other) {
  final _this = this as PagedResponseOfRewardLedgerItem;
  return identical(this, other) || (other.runtimeType == runtimeType&&other is PagedResponseOfRewardLedgerItem&&const DeepCollectionEquality().equals(other.items, _this.items)&&(identical(other.page, _this.page) || other.page == _this.page)&&(identical(other.pageSize, _this.pageSize) || other.pageSize == _this.pageSize)&&(identical(other.totalCount, _this.totalCount) || other.totalCount == _this.totalCount)&&const DeepCollectionEquality().equals(other.additionalProperties, _this.additionalProperties));
}


@override
int get hashCode {
  final _this = this as PagedResponseOfRewardLedgerItem;
  return Object.hash(runtimeType,const DeepCollectionEquality().hash(_this.items),_this.page,_this.pageSize,_this.totalCount,const DeepCollectionEquality().hash(_this.additionalProperties));
}

@override
String toString() {
  final _this = this as PagedResponseOfRewardLedgerItem;
  return 'PagedResponseOfRewardLedgerItem(items: ${_this.items}, page: ${_this.page}, pageSize: ${_this.pageSize}, totalCount: ${_this.totalCount}, additionalProperties: ${_this.additionalProperties})';
}


}

/// @nodoc
abstract mixin class $PagedResponseOfRewardLedgerItemCopyWith<$Res>  {
  factory $PagedResponseOfRewardLedgerItemCopyWith(PagedResponseOfRewardLedgerItem value, $Res Function(PagedResponseOfRewardLedgerItem) _then) = _$PagedResponseOfRewardLedgerItemCopyWithImpl;
@useResult
$Res call({
@JsonKey(required: true, disallowNullValue: true) List<RewardLedgerItem> items,@JsonKey(required: true, disallowNullValue: true, fromJson: PagedResponseOfRewardLedgerItem._read_page, toJson: PagedResponseOfRewardLedgerItem._write_page) int page,@JsonKey(required: true, disallowNullValue: true, fromJson: PagedResponseOfRewardLedgerItem._read_pageSize, toJson: PagedResponseOfRewardLedgerItem._write_pageSize) int pageSize,@JsonKey(required: true, disallowNullValue: true, fromJson: PagedResponseOfRewardLedgerItem._read_totalCount, toJson: PagedResponseOfRewardLedgerItem._write_totalCount) int totalCount,@JsonKey(readValue: PagedResponseOfRewardLedgerItem._extras, fromJson: PagedResponseOfRewardLedgerItem._readExtras, includeToJson: false) Map<String, Object?> additionalProperties
});




}
/// @nodoc
class _$PagedResponseOfRewardLedgerItemCopyWithImpl<$Res>
    implements $PagedResponseOfRewardLedgerItemCopyWith<$Res> {
  _$PagedResponseOfRewardLedgerItemCopyWithImpl(this._self, this._then);

  final PagedResponseOfRewardLedgerItem _self;
  final $Res Function(PagedResponseOfRewardLedgerItem) _then;

/// Create a copy of PagedResponseOfRewardLedgerItem
/// with the given fields replaced by the non-null parameter values.
@pragma('vm:prefer-inline') @override $Res call({Object? items = null,Object? page = null,Object? pageSize = null,Object? totalCount = null,Object? additionalProperties = null,}) {
  return _then(PagedResponseOfRewardLedgerItem(
items: null == items ? _self.items : items // ignore: cast_nullable_to_non_nullable
as List<RewardLedgerItem>,page: null == page ? _self.page : page // ignore: cast_nullable_to_non_nullable
as int,pageSize: null == pageSize ? _self.pageSize : pageSize // ignore: cast_nullable_to_non_nullable
as int,totalCount: null == totalCount ? _self.totalCount : totalCount // ignore: cast_nullable_to_non_nullable
as int,additionalProperties: null == additionalProperties ? _self.additionalProperties : additionalProperties // ignore: cast_nullable_to_non_nullable
as Map<String, Object?>,
  ));
}

}


/// Adds pattern-matching-related methods to [PagedResponseOfRewardLedgerItem].
extension PagedResponseOfRewardLedgerItemPatterns on PagedResponseOfRewardLedgerItem {
/// A variant of `map` that fallback to returning `orElse`.
///
/// It is equivalent to doing:
/// ```dart
/// switch (sealedClass) {
///   case final Subclass value:
///     return ...;
///   case _:
///     return orElse();
/// }
/// ```

@optionalTypeArgs TResult maybeMap<TResult extends Object?>({required TResult orElse(),}){
final _that = this;
switch (_that) {
case _:
  return orElse();

}
}
/// A `switch`-like method, using callbacks.
///
/// Callbacks receives the raw object, upcasted.
/// It is equivalent to doing:
/// ```dart
/// switch (sealedClass) {
///   case final Subclass value:
///     return ...;
///   case final Subclass2 value:
///     return ...;
/// }
/// ```

@optionalTypeArgs TResult map<TResult extends Object?>(){
final _that = this;
switch (_that) {
case _:
  throw StateError('Unexpected subclass');

}
}
/// A variant of `map` that fallback to returning `null`.
///
/// It is equivalent to doing:
/// ```dart
/// switch (sealedClass) {
///   case final Subclass value:
///     return ...;
///   case _:
///     return null;
/// }
/// ```

@optionalTypeArgs TResult? mapOrNull<TResult extends Object?>(){
final _that = this;
switch (_that) {
case _:
  return null;

}
}
/// A variant of `when` that fallback to an `orElse` callback.
///
/// It is equivalent to doing:
/// ```dart
/// switch (sealedClass) {
///   case Subclass(:final field):
///     return ...;
///   case _:
///     return orElse();
/// }
/// ```

@optionalTypeArgs TResult maybeWhen<TResult extends Object?>({required TResult orElse(),}) {final _that = this;
switch (_that) {
case _:
  return orElse();

}
}
/// A `switch`-like method, using callbacks.
///
/// As opposed to `map`, this offers destructuring.
/// It is equivalent to doing:
/// ```dart
/// switch (sealedClass) {
///   case Subclass(:final field):
///     return ...;
///   case Subclass2(:final field2):
///     return ...;
/// }
/// ```

@optionalTypeArgs TResult when<TResult extends Object?>() {final _that = this;
switch (_that) {
case _:
  throw StateError('Unexpected subclass');

}
}
/// A variant of `when` that fallback to returning `null`
///
/// It is equivalent to doing:
/// ```dart
/// switch (sealedClass) {
///   case Subclass(:final field):
///     return ...;
///   case _:
///     return null;
/// }
/// ```

@optionalTypeArgs TResult? whenOrNull<TResult extends Object?>() {final _that = this;
switch (_that) {
case _:
  return null;

}
}

}

// dart format on
