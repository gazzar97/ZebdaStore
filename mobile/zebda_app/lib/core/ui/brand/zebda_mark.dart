import 'dart:math' as math;

import 'package:material_ui/material_ui.dart';

import '../../../app/theme/app_tokens.dart';

part 'zebda_mark_shapes.g.dart';

/// Which part of the mother mark a shape belongs to.
enum MarkPart { badge, mother, plate, finger }

/// One shape of the mark, in the 512 x 512 grid of
/// `design/brand/mother-mark/logo-mark.svg` (generated data; see
/// `zebda_mark_shapes.g.dart`).
///
/// [ops] is a flat op list: `0 x y` move, `1 x y` line,
/// `2 x1 y1 x2 y2 x y` cubic, `3 x1 y1 x y` quadratic, `4` close,
/// `5 l t r b` oval, `6 l t r b radius` rounded rect.
class MarkShape {
  const MarkShape({
    required this.part,
    required this.ops,
    this.layer = -1,
    this.finger = -1,
    this.fill,
    this.stroke,
    this.strokeWidth = 0,
    this.opacity = 1,
    this.roundCap = false,
  });

  final MarkPart part;
  final List<double> ops;

  /// Pyramid layer of a finger shape (0 = base); -1 otherwise.
  final int layer;

  /// Finger index, base layer first; -1 otherwise.
  final int finger;
  final Color? fill;
  final Color? stroke;
  final double strokeWidth;
  final double opacity;
  final bool roundCap;
}

/// Side of the square grid the mark is drawn on.
const double markGrid = 512;

final List<Path> _paths = [for (final s in markShapes) _buildPath(s.ops)];

Path _buildPath(List<double> o) {
  final path = Path();
  var i = 0;
  while (i < o.length) {
    switch (o[i].toInt()) {
      case 0:
        path.moveTo(o[i + 1], o[i + 2]);
        i += 3;
      case 1:
        path.lineTo(o[i + 1], o[i + 2]);
        i += 3;
      case 2:
        path.cubicTo(
          o[i + 1],
          o[i + 2],
          o[i + 3],
          o[i + 4],
          o[i + 5],
          o[i + 6],
        );
        i += 7;
      case 3:
        path.quadraticBezierTo(o[i + 1], o[i + 2], o[i + 3], o[i + 4]);
        i += 5;
      case 4:
        path.close();
        i += 1;
      case 5:
        path.addOval(Rect.fromLTRB(o[i + 1], o[i + 2], o[i + 3], o[i + 4]));
        i += 5;
      case 6:
        // Corner radius comes from the generated data (radius.xl x4).
        final corner = o[i + 5];
        path.addRRect(
          RRect.fromLTRBR(
            o[i + 1],
            o[i + 2],
            o[i + 3],
            o[i + 4],
            Radius.circular(corner),
          ),
        );
        i += 6;
      default:
        throw StateError('Unknown mark op ${o[i]}');
    }
  }
  return path;
}

/// Paints the mother mark. [fingerProgress] gives each finger's build
/// progress (0 = not there yet, 1 = resting on the pile); null paints the
/// finished mark. A finger drops in from above while it fades in, landing
/// with a soft settle.
class ZebdaMarkPainter extends CustomPainter {
  const ZebdaMarkPainter({this.fingerProgress, this.fingersOpacity = 1});

  final List<double>? fingerProgress;

  /// Extra opacity for all fingers (used to clear the pile before a rebuild).
  final double fingersOpacity;

  /// How far (in grid units) a finger falls before it lands.
  static const double dropDistance = 46;

  @override
  void paint(Canvas canvas, Size size) {
    canvas
      ..save()
      ..scale(size.width / markGrid, size.height / markGrid);
    var i = 0;
    while (i < markShapes.length) {
      final shape = markShapes[i];
      if (shape.part != MarkPart.finger) {
        _paintShape(canvas, i);
        i++;
        continue;
      }
      // All shapes of one finger are consecutive: paint them as a group.
      final finger = shape.finger;
      final start = i;
      while (i < markShapes.length && markShapes[i].finger == finger) {
        i++;
      }
      _paintFinger(canvas, finger, start, i);
    }
    canvas.restore();
  }

  void _paintFinger(Canvas canvas, int finger, int from, int to) {
    final t = (fingerProgress?[finger] ?? 1).clamp(0.0, 1.0);
    final alpha = (math.min(1, t * 2) * fingersOpacity).clamp(0.0, 1.0);
    if (alpha <= 0) {
      return;
    }
    final fall = (1 - Curves.easeOutBack.transform(t)) * dropDistance;
    final opaque = alpha >= 1;
    canvas.save();
    if (!opaque) {
      canvas.saveLayer(
        const Rect.fromLTWH(0, 0, markGrid, markGrid),
        // Only the alpha of a layer paint matters.
        Paint()..color = AppColors.scrim.withValues(alpha: alpha),
      );
    }
    canvas.translate(0, -fall);
    for (var j = from; j < to; j++) {
      _paintShape(canvas, j);
    }
    if (!opaque) {
      canvas.restore();
    }
    canvas.restore();
  }

  void _paintShape(Canvas canvas, int index) {
    final shape = markShapes[index];
    final path = _paths[index];
    if (shape.fill case final fill?) {
      canvas.drawPath(
        path,
        Paint()
          ..isAntiAlias = true
          ..color = fill.withValues(alpha: shape.opacity),
      );
    }
    if (shape.stroke case final stroke?) {
      canvas.drawPath(
        path,
        Paint()
          ..isAntiAlias = true
          ..style = PaintingStyle.stroke
          ..strokeWidth = shape.strokeWidth
          ..strokeJoin = StrokeJoin.round
          ..strokeCap = shape.roundCap ? StrokeCap.round : StrokeCap.butt
          ..color = stroke.withValues(alpha: shape.opacity),
      );
    }
  }

  @override
  bool shouldRepaint(ZebdaMarkPainter old) =>
      old.fingersOpacity != fingersOpacity ||
      !_sameProgress(old.fingerProgress, fingerProgress);

  static bool _sameProgress(List<double>? a, List<double>? b) {
    if (identical(a, b)) {
      return true;
    }
    if (a == null || b == null || a.length != b.length) {
      return false;
    }
    for (var i = 0; i < a.length; i++) {
      if (a[i] != b[i]) {
        return false;
      }
    }
    return true;
  }
}

/// The finished mother mark at [size] (decorative; give it semantics at the
/// call site when it carries meaning).
class ZebdaMark extends StatelessWidget {
  const ZebdaMark({required this.size, super.key});

  final double size;

  @override
  Widget build(BuildContext context) => ExcludeSemantics(
    child: CustomPaint(
      size: Size.square(size),
      painter: const ZebdaMarkPainter(),
    ),
  );
}

/// Timeline of the splash build, in seconds: the mother already holds the
/// empty plate; the fingers drop in one by one, base layer first (4, 3, 2,
/// 1), then the finished mark holds and, while the app is still loading, the
/// pile clears and builds again.
abstract final class MarkBuildTimeline {
  static const double startDelay = 0.25;
  static const double layerGap = 0.32;
  static const double fingerGap = 0.08;
  static const double fingerDuration = 0.42;
  static const double holdEnd = 2.35;
  static const double clearEnd = 2.65;
  static const double cycle = 2.8;

  static final List<double> _starts = _computeStarts();

  static List<double> _computeStarts() {
    final starts = List<double>.filled(markFingerCount, 0);
    final indexInLayer = <int, int>{};
    for (final shape in markShapes) {
      if (shape.part != MarkPart.finger) {
        continue;
      }
      final finger = shape.finger;
      if (starts[finger] != 0) {
        continue;
      }
      final j = indexInLayer[shape.layer] ?? 0;
      indexInLayer[shape.layer] = j + 1;
      starts[finger] = startDelay + shape.layer * layerGap + j * fingerGap;
    }
    return starts;
  }

  /// When the last finger has landed: the first full build is done.
  static double get buildEnd => _starts.reduce(math.max) + fingerDuration;

  /// Each finger's progress at [seconds] into a cycle.
  static List<double> progressAt(double seconds) => [
    for (final start in _starts)
      ((seconds - start) / fingerDuration).clamp(0.0, 1.0),
  ];

  /// Opacity of the whole pile at [seconds] into a cycle (clears before the
  /// next rebuild).
  static double pileOpacityAt(double seconds) {
    if (seconds <= holdEnd) {
      return 1;
    }
    if (seconds >= clearEnd) {
      return 0;
    }
    return 1 - (seconds - holdEnd) / (clearEnd - holdEnd);
  }
}

/// The splash mark: builds the butter-finger pyramid layer by layer and
/// repeats while [loading]; calls [onFirstBuild] once the first build has
/// finished. With reduced motion (`MediaQuery.disableAnimations`) it shows
/// the finished mark and reports the build as done at once. When [loading]
/// turns false it finishes (or stays on) the full mark.
class AnimatedZebdaMark extends StatefulWidget {
  const AnimatedZebdaMark({
    required this.size,
    this.loading = true,
    this.onFirstBuild,
    super.key,
  });

  final double size;
  final bool loading;
  final VoidCallback? onFirstBuild;

  @override
  State<AnimatedZebdaMark> createState() => _AnimatedZebdaMarkState();
}

class _AnimatedZebdaMarkState extends State<AnimatedZebdaMark>
    with SingleTickerProviderStateMixin {
  late final AnimationController _controller = AnimationController(
    vsync: this,
    duration: Duration(milliseconds: (MarkBuildTimeline.cycle * 1000).round()),
  )..addListener(_onTick);

  bool _reported = false;
  bool _started = false;

  double get _buildEndValue =>
      MarkBuildTimeline.buildEnd / MarkBuildTimeline.cycle;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    if (_started) {
      return;
    }
    _started = true;
    if (MediaQuery.disableAnimationsOf(context)) {
      _controller.value = _buildEndValue; // reports via _onTick
    } else {
      _run();
    }
  }

  @override
  void didUpdateWidget(AnimatedZebdaMark old) {
    super.didUpdateWidget(old);
    if (old.loading != widget.loading) {
      _run();
    }
  }

  void _run() {
    if (MediaQuery.disableAnimationsOf(context)) {
      return;
    }
    if (widget.loading) {
      if (!_controller.isAnimating) {
        _controller.repeat();
      }
    } else if (_controller.value <= _buildEndValue) {
      // Finish the current build and stay on the full mark.
      _controller.animateTo(_buildEndValue);
    } else {
      // Mid-clear or between cycles: come back to the full mark.
      _controller
        ..stop()
        ..value = _buildEndValue;
    }
  }

  void _onTick() {
    if (!_reported && _controller.value >= _buildEndValue) {
      _report();
    }
  }

  void _report() {
    if (_reported) {
      return;
    }
    _reported = true;
    // After the frame: this may run during build (a value set from
    // didChangeDependencies / didUpdateWidget) and listeners update app state.
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted) {
        widget.onFirstBuild?.call();
      }
    });
  }

  @override
  void dispose() {
    _controller.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => ExcludeSemantics(
    child: AnimatedBuilder(
      animation: _controller,
      builder: (context, _) {
        final seconds = _controller.value * MarkBuildTimeline.cycle;
        return CustomPaint(
          size: Size.square(widget.size),
          painter: ZebdaMarkPainter(
            fingerProgress: MarkBuildTimeline.progressAt(seconds),
            fingersOpacity: MarkBuildTimeline.pileOpacityAt(seconds),
          ),
        );
      },
    ),
  );
}
