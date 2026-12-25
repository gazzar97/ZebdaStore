// GENERATED CODE - DO NOT MODIFY BY HAND
// coverage:ignore-file
// ignore_for_file: type=lint, type=warning, deprecated_member_use, deprecated_member_use_from_same_package
// ignore_for_file: unused_element, deprecated_member_use, deprecated_member_use_from_same_package, use_function_type_syntax_for_parameters, unnecessary_const, avoid_init_to_null, invalid_override_different_default_values_named, prefer_expression_function_bodies, annotate_overrides, invalid_annotation_target, unnecessary_question_mark

part of 'group_order_summary.dart';

// **************************************************************************
// FreezedGenerator
// **************************************************************************

// GENERATED CODE - DO NOT MODIFY BY HAND
// dart format off
T _$identity<T>(T value) => value;
/// @nodoc
mixin _$GroupOrderSummary {


/// Create a copy of GroupOrderSummary
/// with the given fields replaced by the non-null parameter values.
@JsonKey(includeFromJson: false, includeToJson: false)
@pragma('vm:prefer-inline')
$GroupOrderSummaryCopyWith<GroupOrderSummary> get copyWith => _$GroupOrderSummaryCopyWithImpl<GroupOrderSummary>(this as GroupOrderSummary, _$identity);



@override
bool operator ==(Object other) {
  final _this = this as GroupOrderSummary;
  return identical(this, other) || (other.runtimeType == runtimeType&&other is GroupOrderSummary&&(identical(other.id, _this.id) || other.id == _this.id)&&(identical(other.campaignTitle, _this.campaignTitle) || other.campaignTitle == _this.campaignTitle)&&(identical(other.organiserFirstName, _this.organiserFirstName) || other.organiserFirstName == _this.organiserFirstName)&&(identical(other.viewerRole, _this.viewerRole) || other.viewerRole == _this.viewerRole)&&(identical(other.status, _this.status) || other.status == _this.status)&&(identical(other.memberCount, _this.memberCount) || other.memberCount == _this.memberCount)&&(identical(other.expiresAt, _this.expiresAt) || other.expiresAt == _this.expiresAt)&&(identical(other.secondsRemaining, _this.secondsRemaining) || other.secondsRemaining == _this.secondsRemaining)&&(identical(other.createdAt, _this.createdAt) || other.createdAt == _this.createdAt)&&const DeepCollectionEquality().equals(other.additionalProperties, _this.additionalProperties));
}


@override
int get hashCode {
  final _this = this as GroupOrderSummary;
  return Object.hash(runtimeType,_this.id,_this.campaignTitle,_this.organiserFirstName,_this.viewerRole,_this.status,_this.memberCount,_this.expiresAt,_this.secondsRemaining,_this.createdAt,const DeepCollectionEquality().hash(_this.additionalProperties));
}

@override
String toString() {
  final _this = this as GroupOrderSummary;
  return 'GroupOrderSummary(id: ${_this.id}, campaignTitle: ${_this.campaignTitle}, organiserFirstName: ${_this.organiserFirstName}, viewerRole: ${_this.viewerRole}, status: ${_this.status}, memberCount: ${_this.memberCount}, expiresAt: ${_this.expiresAt}, secondsRemaining: ${_this.secondsRemaining}, createdAt: ${_this.createdAt}, additionalProperties: ${_this.additionalProperties})';
}


}

/// @nodoc
abstract mixin class $GroupOrderSummaryCopyWith<$Res>  {
  factory $GroupOrderSummaryCopyWith(GroupOrderSummary value, $Res Function(GroupOrderSummary) _then) = _$GroupOrderSummaryCopyWithImpl;
@useResult
$Res call({
@JsonKey(required: true, disallowNullValue: true) String id,@JsonKey(required: true, disallowNullValue: true) String campaignTitle,@JsonKey(required: true, disallowNullValue: true) String organiserFirstName,@JsonKey(required: true, disallowNullValue: true, fromJson: GroupOrderSummary._read_viewerRole, toJson: GroupOrderSummary._write_viewerRole) GroupMemberRole viewerRole,@JsonKey(required: true, disallowNullValue: true, fromJson: GroupOrderSummary._read_status, toJson: GroupOrderSummary._write_status) GroupOrderStatus status,@JsonKey(required: true, disallowNullValue: true, fromJson: GroupOrderSummary._read_memberCount, toJson: GroupOrderSummary._write_memberCount) int memberCount,@JsonKey(required: true, disallowNullValue: true, fromJson: GroupOrderSummary._read_expiresAt, toJson: GroupOrderSummary._write_expiresAt) DateTime expiresAt,@JsonKey(required: true, disallowNullValue: true, fromJson: GroupOrderSummary._read_secondsRemaining, toJson: GroupOrderSummary._write_secondsRemaining) int secondsRemaining,@JsonKey(required: true, disallowNullValue: true, fromJson: GroupOrderSummary._read_createdAt, toJson: GroupOrderSummary._write_createdAt) DateTime createdAt,@JsonKey(readValue: GroupOrderSummary._extras, fromJson: GroupOrderSummary._readExtras, includeToJson: false) Map<String, Object?> additionalProperties
});




}
/// @nodoc
class _$GroupOrderSummaryCopyWithImpl<$Res>
    implements $GroupOrderSummaryCopyWith<$Res> {
  _$GroupOrderSummaryCopyWithImpl(this._self, this._then);

  final GroupOrderSummary _self;
  final $Res Function(GroupOrderSummary) _then;

/// Create a copy of GroupOrderSummary
/// with the given fields replaced by the non-null parameter values.
@pragma('vm:prefer-inline') @override $Res call({Object? id = null,Object? campaignTitle = null,Object? organiserFirstName = null,Object? viewerRole = null,Object? status = null,Object? memberCount = null,Object? expiresAt = null,Object? secondsRemaining = null,Object? createdAt = null,Object? additionalProperties = null,}) {
  return _then(GroupOrderSummary(
id: null == id ? _self.id : id // ignore: cast_nullable_to_non_nullable
as String,campaignTitle: null == campaignTitle ? _self.campaignTitle : campaignTitle // ignore: cast_nullable_to_non_nullable
as String,organiserFirstName: null == organiserFirstName ? _self.organiserFirstName : organiserFirstName // ignore: cast_nullable_to_non_nullable
as String,viewerRole: null == viewerRole ? _self.viewerRole : viewerRole // ignore: cast_nullable_to_non_nullable
as GroupMemberRole,status: null == status ? _self.status : status // ignore: cast_nullable_to_non_nullable
as GroupOrderStatus,memberCount: null == memberCount ? _self.memberCount : memberCount // ignore: cast_nullable_to_non_nullable
as int,expiresAt: null == expiresAt ? _self.expiresAt : expiresAt // ignore: cast_nullable_to_non_nullable
as DateTime,secondsRemaining: null == secondsRemaining ? _self.secondsRemaining : secondsRemaining // ignore: cast_nullable_to_non_nullable
as int,createdAt: null == createdAt ? _self.createdAt : createdAt // ignore: cast_nullable_to_non_nullable
as DateTime,additionalProperties: null == additionalProperties ? _self.additionalProperties : additionalProperties // ignore: cast_nullable_to_non_nullable
as Map<String, Object?>,
  ));
}

}


/// Adds pattern-matching-related methods to [GroupOrderSummary].
extension GroupOrderSummaryPatterns on GroupOrderSummary {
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
