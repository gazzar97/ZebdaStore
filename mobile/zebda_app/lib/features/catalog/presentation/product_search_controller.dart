import 'dart:async';

import 'package:riverpod_annotation/riverpod_annotation.dart';

import '../domain/catalog.dart';

part 'product_search_controller.g.dart';

/// State of M07: what the user typed and the query being searched.
final class SearchState {
  const SearchState({this.text = '', this.query});

  /// Current field text.
  final String text;

  /// The debounced query whose results are shown (sort `Relevance`), or
  /// `null` while the text is shorter than [ProductSearchController.minLength].
  final ProductQuery? query;
}

/// M07 search input: starts a search [debounce] after the last keystroke
/// once the trimmed text has [minLength] characters. Results and paging
/// come from `productListingControllerProvider(state.query)`; each query
/// is its own provider instance, so an earlier, slower response can never
/// replace the results of a newer query.
///
/// (Named `ProductSearchController` because Material already has a
/// `SearchController`.)
@riverpod
class ProductSearchController extends _$ProductSearchController {
  static const minLength = 2;
  static const debounce = Duration(milliseconds: 300);

  /// Longest `q` the API accepts, in UTF-16 code units (06 §2.3: 400
  /// above it).
  static const maxQueryLength = 100;

  Timer? _timer;

  @override
  SearchState build() {
    ref.onDispose(() => _timer?.cancel());
    return const SearchState();
  }

  /// Field changed: debounces the search.
  void textChanged(String text) {
    _timer?.cancel();
    final query = _queryFor(text);
    if (query == null) {
      state = SearchState(text: text);
      return;
    }
    state = SearchState(text: text, query: state.query);
    _timer = Timer(debounce, () {
      if (ref.mounted) {
        state = SearchState(text: state.text, query: query);
      }
    });
  }

  /// Submitted (keyboard action or a recent search tapped): searches now.
  /// Returns the searched text (trimmed) or `null` when it is too short.
  String? submit(String text) {
    _timer?.cancel();
    final query = _queryFor(text);
    state = SearchState(text: text, query: query);
    return query?.q;
  }

  static ProductQuery? _queryFor(String text) {
    final trimmed = text.trim();
    if (trimmed.length < minLength) {
      return null;
    }
    return ProductQuery(q: capQuery(trimmed), sort: ProductSort.relevance);
  }

  /// [text] cut to [maxQueryLength] UTF-16 code units, never splitting a
  /// surrogate pair; trailing spaces left by the cut are removed.
  static String capQuery(String text) {
    if (text.length <= maxQueryLength) {
      return text;
    }
    var end = maxQueryLength;
    final last = text.codeUnitAt(end - 1);
    if (last >= 0xD800 && last <= 0xDBFF) {
      end--;
    }
    return text.substring(0, end).trimRight();
  }
}
