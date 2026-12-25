// GENERATED CODE - DO NOT MODIFY BY HAND
// coverage:ignore-file
// ignore_for_file: type=lint, type=warning, deprecated_member_use, deprecated_member_use_from_same_package
// ignore_for_file: unused_element, deprecated_member_use, deprecated_member_use_from_same_package, use_function_type_syntax_for_parameters, unnecessary_const, avoid_init_to_null, invalid_override_different_default_values_named, prefer_expression_function_bodies, annotate_overrides, invalid_annotation_target, unnecessary_question_mark

part of 'group_invite_preview.dart';

// **************************************************************************
// FreezedGenerator
// **************************************************************************

// GENERATED CODE - DO NOT MODIFY BY HAND
// dart format off
T _$identity<T>(T value) => value;
/// @nodoc
mixin _$GroupInvitePreview {


/// Create a copy of GroupInvitePreview
/// with the given fields replaced by the non-null parameter values.
@JsonKey(includeFromJson: false, includeToJson: false)
@pragma('vm:prefer-inline')
$GroupInvitePreviewCopyWith<GroupInvitePreview> get copyWith => _$GroupInvitePreviewCopyWithImpl<GroupInvitePreview>(this as GroupInvitePreview, _$identity);



@override
bool operator ==(Object other) {
  final _this = this as GroupInvitePreview;
  return identical(this, other) || (other.runtimeType == runtimeType&&other is GroupInvitePreview&&(identical(other.status, _this.status) || other.status == _this.status)&&(identical(other.organiserFirstName, _this.organiserFirstName) || other.organiserFirstName == _this.organiserFirstName)&&(identical(other.campaignTitle, _this.campaignTitle) || other.campaignTitle == _this.campaignTitle)&&(identical(other.participationRuleText, _this.participationRuleText) || other.participationRuleText == _this.participationRuleText)&&(identical(other.rewardText, _this.rewardText) || other.rewardText == _this.rewardText)&&(identical(other.inviteeRewardText, _this.inviteeRewardText) || other.inviteeRewardText == _this.inviteeRewardText)&&(identical(other.memberCount, _this.memberCount) || other.memberCount == _this.memberCount)&&(identical(other.isFull, _this.isFull) || other.isFull == _this.isFull)&&(identical(other.expiresAt, _this.expiresAt) || other.expiresAt == _this.expiresAt)&&(identical(other.secondsRemaining, _this.secondsRemaining) || other.secondsRemaining == _this.secondsRemaining)&&const DeepCollectionEquality().equals(other.additionalProperties, _this.additionalProperties));
}


@override
int get hashCode {
  final _this = this as GroupInvitePreview;
  return Object.hash(runtimeType,_this.status,_this.organiserFirstName,_this.campaignTitle,_this.participationRuleText,_this.rewardText,_this.inviteeRewardText,_this.memberCount,_this.isFull,_this.expiresAt,_this.secondsRemaining,const DeepCollectionEquality().hash(_this.additionalProperties));
}

@override
String toString() {
  final _this = this as GroupInvitePreview;
  return 'GroupInvitePreview(status: ${_this.status}, organiserFirstName: ${_this.organiserFirstName}, campaignTitle: ${_this.campaignTitle}, participationRuleText: ${_this.participationRuleText}, rewardText: ${_this.rewardText}, inviteeRewardText: ${_this.inviteeRewardText}, memberCount: ${_this.memberCount}, isFull: ${_this.isFull}, expiresAt: ${_this.expiresAt}, secondsRemaining: ${_this.secondsRemaining}, additionalProperties: ${_this.additionalProperties})';
}


}

/// @nodoc
abstract mixin class $GroupInvitePreviewCopyWith<$Res>  {
  factory $GroupInvitePreviewCopyWith(GroupInvitePreview value, $Res Function(GroupInvitePreview) _then) = _$GroupInvitePreviewCopyWithImpl;
@useResult
$Res call({
@JsonKey(required: true, disallowNullValue: true, fromJson: GroupInvitePreview._read_status, toJson: GroupInvitePreview._write_status) GroupOrderStatus status,@JsonKey(required: true, disallowNullValue: true) String organiserFirstName,@JsonKey(required: true, disallowNullValue: true) String campaignTitle,@JsonKey(required: true, disallowNullValue: true) String participationRuleText,@JsonKey(required: true, disallowNullValue: true) String rewardText,@JsonKey(required: true) String? inviteeRewardText,@JsonKey(required: true, disallowNullValue: true, fromJson: GroupInvitePreview._read_memberCount, toJson: GroupInvitePreview._write_memberCount) int memberCount,@JsonKey(required: true, disallowNullValue: true) bool isFull,@JsonKey(required: true, disallowNullValue: true, fromJson: GroupInvitePreview._read_expiresAt, toJson: GroupInvitePreview._write_expiresAt) DateTime expiresAt,@JsonKey(required: true, disallowNullValue: true, fromJson: GroupInvitePreview._read_secondsRemaining, toJson: GroupInvitePreview._write_secondsRemaining) int secondsRemaining,@JsonKey(readValue: GroupInvitePreview._extras, fromJson: GroupInvitePreview._readExtras, includeToJson: false) Map<String, Object?> additionalProperties
});




}
/// @nodoc
class _$GroupInvitePreviewCopyWithImpl<$Res>
    implements $GroupInvitePreviewCopyWith<$Res> {
  _$GroupInvitePreviewCopyWithImpl(this._self, this._then);

  final GroupInvitePreview _self;
  final $Res Function(GroupInvitePreview) _then;

/// Create a copy of GroupInvitePreview
/// with the given fields replaced by the non-null parameter values.
@pragma('vm:prefer-inline') @override $Res call({Object? status = null,Object? organiserFirstName = null,Object? campaignTitle = null,Object? participationRuleText = null,Object? rewardText = null,Object? inviteeRewardText = freezed,Object? memberCount = null,Object? isFull = null,Object? expiresAt = null,Object? secondsRemaining = null,Object? additionalProperties = null,}) {
  return _then(GroupInvitePreview(
status: null == status ? _self.status : status // ignore: cast_nullable_to_non_nullable
as GroupOrderStatus,organiserFirstName: null == organiserFirstName ? _self.organiserFirstName : organiserFirstName // ignore: cast_nullable_to_non_nullable
as String,campaignTitle: null == campaignTitle ? _self.campaignTitle : campaignTitle // ignore: cast_nullable_to_non_nullable
as String,participationRuleText: null == participationRuleText ? _self.participationRuleText : participationRuleText // ignore: cast_nullable_to_non_nullable
as String,rewardText: null == rewardText ? _self.rewardText : rewardText // ignore: cast_nullable_to_non_nullable
as String,inviteeRewardText: freezed == inviteeRewardText ? _self.inviteeRewardText : inviteeRewardText // ignore: cast_nullable_to_non_nullable
as String?,memberCount: null == memberCount ? _self.memberCount : memberCount // ignore: cast_nullable_to_non_nullable
as int,isFull: null == isFull ? _self.isFull : isFull // ignore: cast_nullable_to_non_nullable
as bool,expiresAt: null == expiresAt ? _self.expiresAt : expiresAt // ignore: cast_nullable_to_non_nullable
as DateTime,secondsRemaining: null == secondsRemaining ? _self.secondsRemaining : secondsRemaining // ignore: cast_nullable_to_non_nullable
as int,additionalProperties: null == additionalProperties ? _self.additionalProperties : additionalProperties // ignore: cast_nullable_to_non_nullable
as Map<String, Object?>,
  ));
}

}


/// Adds pattern-matching-related methods to [GroupInvitePreview].
extension GroupInvitePreviewPatterns on GroupInvitePreview {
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
