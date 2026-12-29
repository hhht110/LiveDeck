using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace LiveDeck
{
    public sealed class WaveformBar : FrameworkElement
    {
        private enum DragMode
        {
            None,
            Seek,
            TrimStart,
            TrimEnd
        }

        private const double PadX = 3.0;
        private const double PadY = 1.5;
        private const double MinTrimSpanRatio = 0.015;
        private const double EdgeHitRadius = 7.0;

        private static readonly Brush TrackBgBrush;
        private static readonly Pen TrackBorderPen;
        private static readonly Pen TrackBorderActivePen;
        private static readonly Pen TrackBorderPflPen;
        private static readonly Pen CenterLinePen;
        private static readonly Pen GridLinePen;

        private static readonly Brush LightTrackBgBrush;
        private static readonly Pen LightTrackBorderPen;
        private static readonly Pen LightTrackBorderActivePen;
        private static readonly Pen LightTrackBorderPausePen;
        private static readonly Pen LightTrackBorderPflPen;
        private static readonly Pen LightCenterLinePen;
        private static readonly Pen LightGridLinePen;

        private static readonly Brush UnplayedBarBrush;
        private static readonly Brush PlayingBarBrush;
        private static readonly Brush PlayingCoreBrush;
        private static readonly Brush PausedBarBrush;
        private static readonly Brush CueBarBrush;
        private static readonly Brush PflCoreBrush;
        private static readonly Brush PlaceholderBarBrush;

        private static readonly Brush LightUnplayedBarBrush;
        private static readonly Brush LightActiveUpcomingBarBrush;
        private static readonly Brush LightPlayingBarBrush;
        private static readonly Brush LightPlayingCoreBrush;
        private static readonly Brush LightPausedUpcomingBarBrush;
        private static readonly Brush LightPausedBarBrush;
        private static readonly Brush LightPflUpcomingBarBrush;
        private static readonly Brush LightPflBarBrush;
        private static readonly Brush LightPlaceholderBarBrush;

        private static readonly Brush CueLineBrush;
        private static readonly Brush TrimMaskBrush;
        private static readonly Brush LightTrimMaskBrush;
        private static readonly Brush ActiveFrameLineBrush;
        private static readonly Brush TrimHandleLeftIdleBrush;
        private static readonly Brush TrimHandleLeftActiveBrush;
        private static readonly Brush TrimHandleRightIdleBrush;
        private static readonly Brush TrimHandleRightActiveBrush;
        private static readonly Brush HandleGripBrush;
        private static readonly Brush PlayheadBrush;
        private static readonly Pen PlayheadOutlinePen;
        private static readonly Brush LightPlayheadPlayBrush;
        private static readonly Brush LightPlayheadPauseBrush;
        private static readonly Brush LightPlayheadPflBrush;
        private static readonly Pen LightPlayheadOutlinePen;
        private static readonly Brush CueBadgeBrush;
        private static readonly Brush IntroZoneBrush;
        private static readonly Brush IntroLineBrush;
        private static readonly Brush IntroCapBrush;

        static WaveformBar()
        {
            // Clean borderless slate-navy dark theme (bottom master TransportWaveform — sits directly on panel)
            TrackBgBrush = Brushes.Transparent;
            TrackBorderPen = null;
            TrackBorderActivePen = null;
            TrackBorderPflPen = null;
            CenterLinePen = CreateFrozenPen(48, 68, 96, 1.0);         // #304460
            GridLinePen = CreateFrozenPen(38, 54, 78, 1.0);           // #26364E

            // Crisp borderless white theme (song-slot waveform pills — outer oledCapsule draws the rounded frame)
            LightTrackBgBrush = Brushes.Transparent;
            LightTrackBorderPen = null;
            LightTrackBorderActivePen = null;
            LightTrackBorderPausePen = null;
            LightTrackBorderPflPen = null;
            LightCenterLinePen = CreateFrozenPen(226, 232, 240, 1.0); // #E2E8F0
            LightGridLinePen = CreateFrozenPen(241, 245, 249, 1.0);   // #F1F5F9

            UnplayedBarBrush = CreateFrozenBrush(90, 118, 150);       // #5A7696 slate-blue for upcoming waveform
            PlayingBarBrush = CreateFrozenBrush(34, 197, 94);         // #22C55E uniform bright emerald
            PlayingCoreBrush = PlayingBarBrush;                       // Uniform tip-to-tip (no dark top/bottom band!)
            PausedBarBrush = CreateFrozenBrush(245, 158, 11);         // High-contrast amber when paused
            CueBarBrush = CreateFrozenBrush(56, 189, 248);            // Sky blue up to saved start cue / PFL preview
            PflCoreBrush = CreateFrozenBrush(125, 211, 252);          // Bright sky-blue inner core for PFL
            PlaceholderBarBrush = CreateFrozenBrush(62, 82, 108);

            LightUnplayedBarBrush = CreateFrozenBrush(148, 163, 184);       // #94A3B8 calm cool silver-slate
            LightActiveUpcomingBarBrush = CreateFrozenBrush(110, 231, 183); // #6EE7B7 fresh soft emerald
            LightPlayingBarBrush = CreateFrozenBrush(34, 197, 94);          // #22C55E pure emerald (matches bottom bar)
            LightPlayingCoreBrush = LightPlayingBarBrush;                   // Uniform tip-to-tip (no dark caps!)
            LightPausedUpcomingBarBrush = CreateFrozenBrush(252, 211, 77);  // #FCD34D
            LightPausedBarBrush = CreateFrozenBrush(217, 119, 6);           // #D97706
            LightPflUpcomingBarBrush = CreateFrozenBrush(253, 186, 116);    // #FDBA74
            LightPflBarBrush = CreateFrozenBrush(234, 88, 12);              // #EA580C
            LightPlaceholderBarBrush = CreateFrozenBrush(203, 213, 225);    // #CBD5E1

            CueLineBrush = CreateFrozenBrush(56, 189, 248);
            var mask = new SolidColorBrush(Color.FromArgb(140, 15, 24, 38));
            mask.Freeze();
            TrimMaskBrush = mask;

            var lMask = new SolidColorBrush(Color.FromArgb(165, 241, 245, 249));
            lMask.Freeze();
            LightTrimMaskBrush = lMask;

            var frame = new SolidColorBrush(Color.FromArgb(205, 34, 197, 94));
            frame.Freeze();
            ActiveFrameLineBrush = frame;

            var lIdle = new SolidColorBrush(Color.FromArgb(155, 52, 211, 153));
            lIdle.Freeze();
            TrimHandleLeftIdleBrush = lIdle;
            TrimHandleLeftActiveBrush = CreateFrozenBrush(56, 189, 248);

            var rIdle = new SolidColorBrush(Color.FromArgb(155, 52, 211, 153));
            rIdle.Freeze();
            TrimHandleRightIdleBrush = rIdle;
            TrimHandleRightActiveBrush = CreateFrozenBrush(52, 211, 153);

            var grip = new SolidColorBrush(Color.FromArgb(230, 15, 23, 42));
            grip.Freeze();
            HandleGripBrush = grip;

            PlayheadBrush = CreateFrozenBrush(255, 255, 255);
            PlayheadOutlinePen = CreateFrozenPen(15, 23, 42, 0.8);
            LightPlayheadPlayBrush = CreateFrozenBrush(22, 163, 74);        // #16A34A crisp emerald playhead
            LightPlayheadPauseBrush = CreateFrozenBrush(180, 83, 9);        // #B45309
            LightPlayheadPflBrush = CreateFrozenBrush(194, 65, 12);         // #C2410C
            LightPlayheadOutlinePen = CreateFrozenPen(255, 255, 255, 1.0);
            CueBadgeBrush = CreateFrozenBrush(56, 189, 248);

            var iz = new SolidColorBrush(Color.FromArgb(52, 245, 158, 11));
            iz.Freeze();
            IntroZoneBrush = iz;
            IntroLineBrush = CreateFrozenBrush(245, 158, 11);
            IntroCapBrush = CreateFrozenBrush(251, 191, 36);
        }

        private static SolidColorBrush CreateFrozenBrush(byte r, byte g, byte b)
        {
            var br = new SolidColorBrush(Color.FromRgb(r, g, b));
            br.Freeze();
            return br;
        }

        private static Pen CreateFrozenPen(byte r, byte g, byte b, double thickness)
        {
            var br = CreateFrozenBrush(r, g, b);
            var pen = new Pen(br, thickness);
            pen.Freeze();
            return pen;
        }

        private byte[] _peaks;
        private double _progressRatio;
        private double _cueRatio;
        private double _trimEndRatio = 1.0;
        private double _introRatio;
        private bool _isActive;
        private bool _isPaused;
        private bool _isPfl;
        private bool _isLightTheme;
        private bool _canSeek = true;
        private DragMode _dragMode = DragMode.None;
        private DragMode _hoverEdge = DragMode.None;
        private double _dragRatio;
        private double _dragTrimStartRatio;
        private double _dragTrimEndRatio = 1.0;

        public event Action<double> SeekPreview;
        public event Action<double> SeekCommitted;
        public event Action<double, double> TrimPreview;
        public event Action<double, double> TrimCommitted;

        public WaveformBar()
        {
            Cursor = Cursors.Hand;
            ClipToBounds = true;
        }

        public byte[] Peaks
        {
            get { return _peaks; }
            set
            {
                _peaks = value;
                InvalidateVisual();
            }
        }

        public double ProgressRatio
        {
            get { return _progressRatio; }
            set
            {
                double v = Clamp01(value);
                if (Math.Abs(v - _progressRatio) > 0.0008)
                {
                    _progressRatio = v;
                    if (_dragMode != DragMode.Seek) InvalidateVisual();
                }
            }
        }

        public double CueRatio
        {
            get { return _cueRatio; }
            set
            {
                double v = Clamp01(value);
                if (Math.Abs(v - _cueRatio) > 0.0008)
                {
                    _cueRatio = v;
                    if (_dragMode != DragMode.TrimStart) InvalidateVisual();
                }
            }
        }

        public double TrimEndRatio
        {
            get { return _trimEndRatio; }
            set
            {
                double v = Clamp01(value);
                if (v < 0.01) v = 1.0;
                if (Math.Abs(v - _trimEndRatio) > 0.0008)
                {
                    _trimEndRatio = v;
                    if (_dragMode != DragMode.TrimEnd) InvalidateVisual();
                }
            }
        }

        public bool IsActive
        {
            get { return _isActive; }
            set
            {
                if (_isActive != value)
                {
                    _isActive = value;
                    InvalidateVisual();
                }
            }
        }

        public bool IsPaused
        {
            get { return _isPaused; }
            set
            {
                if (_isPaused != value)
                {
                    _isPaused = value;
                    InvalidateVisual();
                }
            }
        }

        public bool IsLightTheme
        {
            get { return _isLightTheme; }
            set
            {
                if (_isLightTheme != value)
                {
                    _isLightTheme = value;
                    InvalidateVisual();
                }
            }
        }

        public bool CanSeek
        {
            get { return _canSeek; }
            set { _canSeek = value; }
        }

        public bool IsDragging
        {
            get { return _dragMode == DragMode.Seek; }
        }

        public bool IsTrimDragging
        {
            get { return _dragMode == DragMode.TrimStart || _dragMode == DragMode.TrimEnd; }
        }

        public void SetState(double progressRatio, double cueRatio, bool isActive, bool isPaused, bool isPfl = false, double introRatio = 0.0, double trimEndRatio = 1.0)
        {
            bool changed = false;
            double p = Clamp01(progressRatio);
            double c = Clamp01(cueRatio);
            double ir = Clamp01(introRatio);
            double te = Clamp01(trimEndRatio);
            if (te <= 0.001) te = 1.0;
            if (te < c + MinTrimSpanRatio) te = Math.Min(1.0, Math.Max(c + MinTrimSpanRatio, te));

            if (_dragMode != DragMode.Seek && Math.Abs(p - _progressRatio) > 0.0008) { _progressRatio = p; changed = true; }
            if (_dragMode != DragMode.TrimStart && Math.Abs(c - _cueRatio) > 0.0008) { _cueRatio = c; changed = true; }
            if (_dragMode != DragMode.TrimEnd && Math.Abs(te - _trimEndRatio) > 0.0008) { _trimEndRatio = te; changed = true; }
            if (Math.Abs(ir - _introRatio) > 0.0008) { _introRatio = ir; changed = true; }
            if (_isActive != isActive) { _isActive = isActive; changed = true; }
            if (_isPaused != isPaused) { _isPaused = isPaused; changed = true; }
            if (_isPfl != isPfl) { _isPfl = isPfl; changed = true; }
            if (changed) InvalidateVisual();
        }

        private static double Clamp01(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return 0.0;
            if (v < 0.0) return 0.0;
            if (v > 1.0) return 1.0;
            return v;
        }

        private double RatioFromX(double x)
        {
            double innerW = Math.Max(1.0, ActualWidth - PadX * 2.0);
            return Clamp01((x - PadX) / innerW);
        }

        private DragMode HitTestEdge(double x)
        {
            if (!_canSeek || ActualWidth <= 20.0) return DragMode.None;
            double innerW = Math.Max(1.0, ActualWidth - PadX * 2.0);
            double leftX = PadX + innerW * _cueRatio;
            double rightX = PadX + innerW * _trimEndRatio;
            double dLeft = Math.Abs(x - leftX);
            double dRight = Math.Abs(x - rightX);

            bool hitLeft = dLeft <= EdgeHitRadius;
            bool hitRight = dRight <= EdgeHitRadius;
            if (hitLeft && hitRight)
            {
                return dLeft <= dRight ? DragMode.TrimStart : DragMode.TrimEnd;
            }
            if (hitLeft) return DragMode.TrimStart;
            if (hitRight) return DragMode.TrimEnd;
            return DragMode.None;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            double x = e.GetPosition(this).X;

            if (_dragMode == DragMode.None)
            {
                var edge = HitTestEdge(x);
                if (edge != _hoverEdge)
                {
                    _hoverEdge = edge;
                    Cursor = (edge == DragMode.TrimStart || edge == DragMode.TrimEnd) ? Cursors.SizeWE : Cursors.Hand;
                    InvalidateVisual();
                }
                return;
            }

            if (!IsMouseCaptured) return;
            e.Handled = true;

            double r = RatioFromX(x);
            if (_dragMode == DragMode.TrimStart)
            {
                double maxStart = Math.Max(0.0, _dragTrimEndRatio - MinTrimSpanRatio);
                _dragTrimStartRatio = Math.Max(0.0, Math.Min(maxStart, r));
                InvalidateVisual();
                var tp = TrimPreview;
                if (tp != null) tp(_dragTrimStartRatio, _dragTrimEndRatio);
            }
            else if (_dragMode == DragMode.TrimEnd)
            {
                double minEnd = Math.Min(1.0, _dragTrimStartRatio + MinTrimSpanRatio);
                _dragTrimEndRatio = Math.Max(minEnd, Math.Min(1.0, r));
                InvalidateVisual();
                var tp = TrimPreview;
                if (tp != null) tp(_dragTrimStartRatio, _dragTrimEndRatio);
            }
            else
            {
                _dragRatio = Math.Max(_cueRatio, Math.Min(_trimEndRatio, r));
                InvalidateVisual();
                var preview = SeekPreview;
                if (preview != null) preview(_dragRatio);
            }
        }

        protected override void OnMouseLeave(MouseEventArgs e)
        {
            base.OnMouseLeave(e);
            if (_dragMode == DragMode.None && _hoverEdge != DragMode.None)
            {
                _hoverEdge = DragMode.None;
                Cursor = Cursors.Hand;
                InvalidateVisual();
            }
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            e.Handled = true;
            if (!_canSeek) return;

            double x = e.GetPosition(this).X;
            var edge = HitTestEdge(x);
            if (edge == DragMode.TrimStart || edge == DragMode.TrimEnd)
            {
                _dragMode = edge;
                _dragTrimStartRatio = _cueRatio;
                _dragTrimEndRatio = _trimEndRatio;
                Cursor = Cursors.SizeWE;
                CaptureMouse();
                InvalidateVisual();
                var tp = TrimPreview;
                if (tp != null) tp(_dragTrimStartRatio, _dragTrimEndRatio);
            }
            else
            {
                _dragMode = DragMode.Seek;
                double r = RatioFromX(x);
                _dragRatio = Math.Max(_cueRatio, Math.Min(_trimEndRatio, r));
                Cursor = Cursors.Hand;
                CaptureMouse();
                InvalidateVisual();
                var preview = SeekPreview;
                if (preview != null) preview(_dragRatio);
            }
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonUp(e);
            e.Handled = true;
            if (_dragMode == DragMode.None) return;

            var finishedMode = _dragMode;
            double x = e.GetPosition(this).X;
            double r = RatioFromX(x);
            _dragMode = DragMode.None;
            if (IsMouseCaptured) ReleaseMouseCapture();

            if (finishedMode == DragMode.TrimStart || finishedMode == DragMode.TrimEnd)
            {
                double startR = _dragTrimStartRatio;
                double endR = _dragTrimEndRatio;
                if (finishedMode == DragMode.TrimStart)
                {
                    double maxStart = Math.Max(0.0, endR - MinTrimSpanRatio);
                    startR = Math.Max(0.0, Math.Min(maxStart, r));
                    if (startR < 0.008) startR = 0.0;
                }
                else
                {
                    double minEnd = Math.Min(1.0, startR + MinTrimSpanRatio);
                    endR = Math.Max(minEnd, Math.Min(1.0, r));
                    if (endR > 0.992) endR = 1.0;
                }
                _cueRatio = startR;
                _trimEndRatio = endR;
                InvalidateVisual();

                var tc = TrimCommitted;
                if (tc != null) tc(startR, endR);
            }
            else
            {
                double committed = Math.Max(_cueRatio, Math.Min(_trimEndRatio, r));
                _progressRatio = committed;
                InvalidateVisual();

                var handler = SeekCommitted;
                if (handler != null) handler(committed);
            }

            var nextEdge = HitTestEdge(x);
            _hoverEdge = nextEdge;
            Cursor = (nextEdge == DragMode.TrimStart || nextEdge == DragMode.TrimEnd) ? Cursors.SizeWE : Cursors.Hand;
        }

        protected override void OnLostMouseCapture(MouseEventArgs e)
        {
            base.OnLostMouseCapture(e);
            if (_dragMode != DragMode.None)
            {
                _dragMode = DragMode.None;
                Cursor = Cursors.Hand;
                InvalidateVisual();
            }
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth;
            double h = ActualHeight;
            if (w <= 4.0 || h <= 4.0) return;

            var bgRect = new Rect(0.5, 0.5, Math.Max(0, w - 1.0), Math.Max(0, h - 1.0));
            Brush bgBrush = _isLightTheme ? LightTrackBgBrush : TrackBgBrush;
            Pen borderPen;
            if (_isLightTheme)
            {
                borderPen = _isActive
                    ? (_isPaused ? LightTrackBorderPausePen : LightTrackBorderActivePen)
                    : (_isPfl ? LightTrackBorderPflPen : LightTrackBorderPen);
            }
            else
            {
                borderPen = (_isActive && !_isPaused) ? TrackBorderActivePen : (_isPfl ? TrackBorderPflPen : TrackBorderPen);
            }
            dc.DrawRoundedRectangle(bgBrush, borderPen, bgRect, 4.0, 4.0);

            double innerW = Math.Max(1.0, w - PadX * 2.0);
            double innerH = Math.Max(2.0, h - PadY * 2.0);
            double midY = h * 0.5;
            double maxHalfH = innerH * (_isLightTheme ? 0.48 : 0.50);

            // Subtle vertical quarter grid lines
            Pen gridPen = _isLightTheme ? LightGridLinePen : GridLinePen;
            Pen centerPen = _isLightTheme ? LightCenterLinePen : CenterLinePen;
            dc.DrawLine(gridPen, new Point(PadX + innerW * 0.25, 2), new Point(PadX + innerW * 0.25, h - 2));
            dc.DrawLine(gridPen, new Point(PadX + innerW * 0.50, 2), new Point(PadX + innerW * 0.50, h - 2));
            dc.DrawLine(gridPen, new Point(PadX + innerW * 0.75, 2), new Point(PadX + innerW * 0.75, h - 2));

            // Center axis
            dc.DrawLine(centerPen, new Point(PadX, midY), new Point(w - PadX, midY));

            double effStartR = (_dragMode == DragMode.TrimStart || _dragMode == DragMode.TrimEnd) ? _dragTrimStartRatio : _cueRatio;
            double effEndR = (_dragMode == DragMode.TrimStart || _dragMode == DragMode.TrimEnd) ? _dragTrimEndRatio : _trimEndRatio;
            double activeRatio = (_dragMode == DragMode.Seek) ? _dragRatio : ((_isActive || _isPfl) ? _progressRatio : effStartR);
            bool showPlayed = (_dragMode == DragMode.Seek) || _isActive || _isPfl || effStartR > 0.0;

            Brush playedBrush;
            Brush playedCoreBrush;
            Brush unplayedBrush;
            if (_isLightTheme)
            {
                if (_isActive)
                {
                    playedBrush = _isPaused ? LightPausedBarBrush : LightPlayingBarBrush;
                    playedCoreBrush = _isPaused ? LightPausedBarBrush : LightPlayingCoreBrush;
                    unplayedBrush = _isPaused ? LightPausedUpcomingBarBrush : LightActiveUpcomingBarBrush;
                }
                else if (_isPfl)
                {
                    playedBrush = LightPflBarBrush;
                    playedCoreBrush = LightPflBarBrush;
                    unplayedBrush = LightPflUpcomingBarBrush;
                }
                else
                {
                    playedBrush = (_dragMode == DragMode.Seek) ? LightPlayingBarBrush : CueBarBrush;
                    playedCoreBrush = playedBrush;
                    unplayedBrush = LightUnplayedBarBrush;
                }
            }
            else
            {
                playedBrush = (_dragMode == DragMode.Seek)
                    ? (_isPfl && !_isActive ? PflCoreBrush : (_isPaused ? PausedBarBrush : PlayingCoreBrush))
                    : (_isActive ? (_isPaused ? PausedBarBrush : PlayingBarBrush) : CueBarBrush);
                playedCoreBrush = (_isActive && !_isPaused && _dragMode != DragMode.Seek)
                    ? PlayingCoreBrush
                    : ((_isPfl && !_isActive && _dragMode != DragMode.Seek) ? PflCoreBrush : playedBrush);
                unplayedBrush = UnplayedBarBrush;
            }

            var peaks = _peaks;
            if (peaks != null && peaks.Length > 0)
            {
                int n = peaks.Length;
                double slotW = innerW / n;
                double barW = Math.Max(1.0, slotW - (slotW >= 3.0 ? 1.0 : 0.45));
                double playX = PadX + innerW * activeRatio;

                for (int i = 0; i < n; i++)
                {
                    double amp = peaks[i] / 255.0;
                    if (amp < 0.06) amp = 0.06;
                    double halfH = Math.Max(1.2, amp * maxHalfH);
                    double x = PadX + i * slotW;
                    double centerX = x + barW * 0.5;
                    bool isLeft = showPlayed && (centerX <= playX);

                    Brush br = isLeft ? playedBrush : unplayedBrush;
                    dc.DrawRectangle(br, null, new Rect(x, midY - halfH, barW, halfH * 2.0));

                    if (isLeft && playedCoreBrush != playedBrush && halfH > 3.0)
                    {
                        double coreH = halfH * 0.55;
                        dc.DrawRectangle(playedCoreBrush, null, new Rect(x, midY - coreH, barW, coreH * 2.0));
                    }
                }
            }
            else
            {
                Brush phBrush = _isLightTheme ? LightPlaceholderBarBrush : PlaceholderBarBrush;
                int n = Math.Max(16, Math.Min(90, (int)(innerW / 5.0)));
                double slotW = innerW / n;
                double barW = Math.Max(1.0, slotW * 0.55);
                for (int i = 0; i < n; i++)
                {
                    double wave = 0.22 + 0.14 * Math.Sin(i * 0.45);
                    double halfH = Math.Max(1.2, wave * maxHalfH);
                    double x = PadX + i * slotW;
                    dc.DrawRectangle(phBrush, null, new Rect(x, midY - halfH, barW, halfH * 2.0));
                }
            }

            double leftX = PadX + innerW * effStartR;
            double rightX = PadX + innerW * effEndR;

            // Translucent amber intro/chorus highlight zone clamped within active trim region
            double topY = _isLightTheme ? 1.0 : 0.0;
            double fullH = _isLightTheme ? Math.Max(0, h - 2.0) : h;
            if (_introRatio > 0.001 && _introRatio <= effEndR + 0.001)
            {
                double startR = (effStartR > 0.001 && effStartR < _introRatio) ? effStartR : effStartR;
                if (_introRatio > startR)
                {
                    double zx = PadX + innerW * startR;
                    double zw = Math.Max(0.0, innerW * (_introRatio - startR));
                    if (zw > 0.5)
                    {
                        dc.DrawRectangle(IntroZoneBrush, null, new Rect(zx, topY, zw, fullH));
                    }
                    double ix = PadX + innerW * _introRatio;
                    dc.DrawRectangle(IntroLineBrush, null, new Rect(ix - 1.0, topY, 2.0, fullH));
                    dc.DrawRectangle(IntroCapBrush, null, new Rect(ix - 3.5, topY, 7.0, 4.0));
                }
            }

            // Darken/veil trimmed-out regions before start & after end
            Brush maskBrush = _isLightTheme ? LightTrimMaskBrush : TrimMaskBrush;
            if (effStartR > 0.002)
            {
                double lw = Math.Max(0.0, leftX - topY);
                if (lw > 0.5) dc.DrawRectangle(maskBrush, null, new Rect(topY, topY, lw, fullH));
            }
            if (effEndR < 0.998)
            {
                double rw = Math.Max(0.0, (w - topY) - rightX);
                if (rw > 0.5) dc.DrawRectangle(maskBrush, null, new Rect(rightX, topY, rw, fullH));
            }

            // Active playback range crisp emerald top & bottom borders when trimmed or dragging edges
            bool anyTrim = (effStartR > 0.002 || effEndR < 0.998);
            bool anyEdgeHot = (_hoverEdge != DragMode.None || _dragMode == DragMode.TrimStart || _dragMode == DragMode.TrimEnd);
            if (anyTrim || anyEdgeHot)
            {
                double spanW = Math.Max(1.0, rightX - leftX);
                dc.DrawRectangle(ActiveFrameLineBrush, null, new Rect(leftX, 1.0, spanW, 1.5));
                dc.DrawRectangle(ActiveFrameLineBrush, null, new Rect(leftX, h - 2.5, spanW, 1.5));
            }

            // Draw left trim/cue edge handle
            bool leftHot = (_hoverEdge == DragMode.TrimStart || _dragMode == DragMode.TrimStart);
            bool leftTrimmed = (effStartR > 0.002);
            Brush leftBrush = (leftHot || leftTrimmed) ? TrimHandleLeftActiveBrush : TrimHandleLeftIdleBrush;
            double leftBarW = leftHot ? 3.5 : (leftTrimmed ? 2.5 : 1.8);
            dc.DrawRectangle(leftBrush, null, new Rect(leftX - leftBarW * 0.5, 1.0, leftBarW, Math.Max(0, h - 2.0)));
            if (leftTrimmed || leftHot)
            {
                dc.DrawRectangle(CueBadgeBrush, null, new Rect(leftX - 3.5, 1.0, 7.0, 4.0));
                dc.DrawRoundedRectangle(leftBrush, null, new Rect(leftX - 2.5, midY - 6.0, 5.0, 12.0), 1.5, 1.5);
                dc.DrawRectangle(HandleGripBrush, null, new Rect(leftX - 0.5, midY - 3.5, 1.0, 7.0));
            }

            // Draw right trim edge handle
            bool rightHot = (_hoverEdge == DragMode.TrimEnd || _dragMode == DragMode.TrimEnd);
            bool rightTrimmed = (effEndR < 0.998);
            Brush rightBrush = (rightHot || rightTrimmed) ? TrimHandleRightActiveBrush : TrimHandleRightIdleBrush;
            double rightBarW = rightHot ? 3.5 : (rightTrimmed ? 2.5 : 1.8);
            dc.DrawRectangle(rightBrush, null, new Rect(rightX - rightBarW * 0.5, 1.0, rightBarW, Math.Max(0, h - 2.0)));
            if (rightTrimmed || rightHot)
            {
                dc.DrawRectangle(TrimHandleRightActiveBrush, null, new Rect(rightX - 3.5, 1.0, 7.0, 4.0));
                dc.DrawRoundedRectangle(rightBrush, null, new Rect(rightX - 2.5, midY - 6.0, 5.0, 12.0), 1.5, 1.5);
                dc.DrawRectangle(HandleGripBrush, null, new Rect(rightX - 0.5, midY - 3.5, 1.0, 7.0));
            }

            // Draw crisp playhead cursor when active, previewing (PFL), or dragging seek
            if (_isActive || _isPfl || _dragMode == DragMode.Seek)
            {
                double px = PadX + innerW * activeRatio;
                if (px < PadX) px = PadX;
                if (px > w - PadX) px = w - PadX;
                Brush phFill = _isLightTheme
                    ? (_isActive ? (_isPaused ? LightPlayheadPauseBrush : LightPlayheadPlayBrush) : (_isPfl ? LightPlayheadPflBrush : LightPlayheadPlayBrush))
                    : PlayheadBrush;
                Pen phPen = _isLightTheme ? LightPlayheadOutlinePen : PlayheadOutlinePen;
                var headRect = new Rect(px - 1.25, 1.0, 2.5, h - 2.0);
                double dotR = _isLightTheme ? 2.4 : 3.0;
                dc.DrawRectangle(phFill, phPen, headRect);
                dc.DrawEllipse(phFill, phPen, new Point(px, 3.5), dotR, dotR);
                dc.DrawEllipse(phFill, phPen, new Point(px, h - 3.5), dotR, dotR);
            }
        }
    }
}
