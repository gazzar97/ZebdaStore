// GENERATED CODE - DO NOT MODIFY BY HAND
// coverage:ignore-file
// ignore_for_file: type=lint, type=warning, deprecated_member_use, deprecated_member_use_from_same_package
// ignore_for_file: unused_element, deprecated_member_use, deprecated_member_use_from_same_package, use_function_type_syntax_for_parameters, unnecessary_const, avoid_init_to_null, invalid_override_different_default_values_named, prefer_expression_function_bodies, annotate_overrides, invalid_annotation_target, unnecessary_question_mark

part of 'group_campaign.dart';

// **************************************************************************
// FreezedGenerator
// **************************************************************************

// GENERATED CODE - DO NOT MODIFY BY HAND
// dart format off
T _$identity<T>(T value) => value;
/// @nodoc
mixin _$GroupCampaign {


/// Create a copy of GroupCampaign
/// with the given fields replaced by the non-null parameter values.
@JsonKey(includeFromJson: false, includeToJson: false)
@pragma('vm:prefer-inline')
$GroupCampaignCopyWith<GroupCampaign> get copyWith => _$GroupCampaignCopyWithImpl<GroupCampaign>(this as GroupCampaign, _$identity);



@override
bool operator ==(Object other) {
  final _this = this as GroupCampaign;
  return identical(this, other) || (other.runtimeType == runtimeType&&other is GroupCampaign&&(identical(other.id, _this.id) || other.id == _this.id)&&(identical(other.title, _this.title) || other.title == _this.title)&&(identical(other.participationRuleText, _this.participationRuleText) || other.participationRuleText == _this.participationRuleText)&&(identical(other.rewardText, _this.rewardText) || other.rewardText == _this.rewardText)&&(identical(other.inviteeRewardText, _this.inviteeRewardText) || other.inviteeRewardText == _this.inviteeRewardText)&&const DeepCollectionEquality().equals(other.additionalProperties, _this.additionalProperties));
}


@override
int get hashCode {
  final _this = this as GroupCampaign;
  return Object.hash(runtimeType,_this.id,_this.title,_this.participationRuleText,_this.rewardText,_this.inviteeRewardText,const DeepCollectionEquality().hash(_this.additionalProperties));
}

@override
String toString() {
  final _this = this as GroupCampaign;
  return 'GroupCampaign(id: ${_this.id}, title: ${_this.title}, participationRuleText: ${_this.participationRuleText}, rewardText: ${_this.rewardText}, inviteeRewardText: ${_this.inviteeRewardText}, additionalProperties: ${_this.additionalProperties})';
}


}

/// @nodoc
abstract mixin class $GroupCampaignCopyWith<$Res>  {
  factory $GroupCampaignCopyWith(GroupCampaign value, $Res Function(GroupCampaign) _then) = _$GroupCampaignCopyWithImpl;
@useResult
$Res call({
@JsonKey(required: true, disallowNullValue: true) String id,@JsonKey(required: true, disallowNullValue: true) String title,@JsonKey(required: true, disallowNullValue: true) String participationRuleText,@JsonKey(required: true, disallowNullValue: true) String rewardText,@JsonKey(required: true) String? inviteeRewardText,@JsonKey(readValue: GroupCampaign._extras, fromJson: GroupCampaign._readExtras, includeToJson: false) Map<String, Object?> additionalProperties
});




}
/// @nodoc
class _$GroupCampaignCopyWithImpl<$Res>
    implements $GroupCampaignCopyWith<$Res> {
  _$GroupCampaignCopyWithImpl(this._self, this._then);

  final GroupCampaign _self;
  final $Res Function(GroupCampaign) _then;

/// Create a copy of GroupCampaign
/// with the given fields replaced by the non-null parameter values.
@pragma('vm:prefer-inline') @override $Res call({Object? id = null,Object? title = null,Object? participationRuleText = null,Object? rewardText = null,Object? inviteeRewardText = freezed,Object? additionalProperties = null,}) {
  return _then(GroupCampaign(
id: null == id ? _self.id : id // ignore: cast_nullable_to_non_nullable
as String,title: null == title ? _self.title : title // ignore: cast_nullable_to_non_nullable
as String,participationRuleText: null == participationRuleText ? _self.participationRuleText : participationRuleText // ignore: cast_nullable_to_non_nullable
as String,rewardText: null == rewardText ? _self.rewardText : rewardText // ignore: cast_nullable_to_non_nullable
as String,inviteeRewardText: freezed == inviteeRewardText ? _self.inviteeRewardText : inviteeRewardText // ignore: cast_nullable_to_non_nullable
as String?,additionalProperties: null == additionalProperties ? _self.additionalProperties : additionalProperties // ignore: cast_nullable_to_non_nullable
as Map<String, Object?>,
  ));
}

}


/// Adds pattern-matching-related methods to [GroupCampaign].
extension GroupCampaignPatterns on GroupCampaign {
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
