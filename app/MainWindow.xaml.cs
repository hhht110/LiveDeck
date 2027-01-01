using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Application = System.Windows.Application;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using DataFormats = System.Windows.DataFormats;
using DragDropEffects = System.Windows.DragDropEffects;
using DragEventArgs = System.Windows.DragEventArgs;
using MessageBox = System.Windows.MessageBox;
using OpenFileDialog = Microsoft.Win32.OpenFileDialog;

namespace LiveDeck
{
    public partial class MainWindow : Window
    {
        private enum NoticeActionKind
        {
            None,
            InstallVbCable,
            RestoreDefaults,
            RestoreMicOnly,
            SwitchMicToCable
        }

        private sealed class PadUiRefs
        {
            public Border RootBorder;
            public ColumnDefinition AccentStripCol;
            public Border AccentStrip;
            public Border TopClickZone;
            public Border BottomSeekBarZone;
            public Border IndexBadge;
            public Border IndexBadgeGlow;
            public Border KeyBadge;
            public Border LiveStatusBadge;
            public System.Windows.Shapes.Ellipse LiveStatusDot;
            public TextBlock TxtLiveStatusBadge;
            public Border OledCapsule;
            public Border TopGlassRim;
            public TextBlock TxtIndex;
            public TextBlock TxtKey;
            public TextBlock TxtTitle;
            public TextBlock TxtSubtitle;
            public TextBlock TxtPlayState;
            public Border CueBadge;
            public TextBlock TxtCueBadge;
            public Border IntroBadge;
            public TextBlock TxtIntroBadge;
            public WaveformBar Waveform;
            public TextBlock TxtCurTime;
            public TextBlock TxtTotalTime;
            public System.Windows.Controls.Button BtnMarkCue;
            public System.Windows.Controls.Button BtnSetCue;
            public System.Windows.Controls.Button BtnQueue;
            public TextBlock TxtQueue;
            public System.Windows.Controls.Button BtnPfl;
            public TextBlock TxtPfl;
            public System.Windows.Shapes.Path IconPflArch;
            public System.Windows.Shapes.Path IconPflCups;
        }

        private static readonly Color[] PadPalette =
        {
            Color.FromRgb(22, 163, 74),   // 01 Broadcast Green
            Color.FromRgb(8, 145, 178),   // 02 Studio Cyan
            Color.FromRgb(124, 58, 237),  // 03 Violet
            Color.FromRgb(217, 119, 6),   // 04 Warm Amber
            Color.FromRgb(37, 99, 235),   // 05 Royal Blue
            Color.FromRgb(219, 39, 119),  // 06 Magenta
            Color.FromRgb(101, 163, 13),  // 07 Olive Lime
            Color.FromRgb(234, 88, 12),   // 08 Orange
            Color.FromRgb(13, 148, 136)   // 09 Teal
        };

        private static readonly SolidColorBrush[] PadAccentBrushes;
        private static readonly SolidColorBrush[] PadIdleStripBrushes;
        private static readonly SolidColorBrush[] PadIdleBorderBrushes;
        private static readonly SolidColorBrush[] PadIdleBgBrushes;
        private static readonly SolidColorBrush[] PadPlayBgBrushes;
        private static readonly LinearGradientBrush BrushPadActivePlayBg;
        private static readonly SolidColorBrush BrushPadActivePlayBorder;
        private static readonly SolidColorBrush BrushPadActiveTitle;
        private static readonly SolidColorBrush BrushPadPauseTitle;
        private static readonly SolidColorBrush BrushPadPflBg;
        private static readonly SolidColorBrush BrushPadPflBorder;
        private static readonly SolidColorBrush BrushPadPflTitle;
        private static readonly SolidColorBrush BrushOledBorderIdle;
        private static readonly SolidColorBrush BrushOledBorderPlay;
        private static readonly SolidColorBrush BrushOledBorderPause;
        private static readonly SolidColorBrush BrushOledBorderPfl;
        private static readonly SolidColorBrush BrushOledCapsuleIdleBg;
        private static readonly SolidColorBrush BrushOledCapsulePlayBg;
        private static readonly SolidColorBrush BrushPadActivePlaySub;
        private static readonly SolidColorBrush BrushPadActivePlayState;
        private static readonly SolidColorBrush BrushPadActiveKeyBg;
        private static readonly SolidColorBrush BrushPadActiveKeyBorder;
        private static readonly SolidColorBrush BrushPadActiveKeyText;
        private static readonly SolidColorBrush BrushTopGlassRim;
        private static readonly SolidColorBrush BrushSfxFlashBg;
        private static readonly SolidColorBrush BrushSfxFlashBorder;
        private static readonly SolidColorBrush BrushSfxFlashText;
        private static readonly string[] BuiltinSfxNames = { "掌声", "欢呼", "笑声", "转场", "叮咚" };
        private static readonly SolidColorBrush BrushPadEmptyStrip;
        private static readonly SolidColorBrush BrushPadIdleBg;
        private static readonly SolidColorBrush BrushPadIdleBorder;
        private static readonly SolidColorBrush BrushPadPlayBg;
        private static readonly SolidColorBrush BrushPadPauseBg;
        private static readonly SolidColorBrush BrushPadPauseBorder;
        private static readonly SolidColorBrush BrushTextPlay;
        private static readonly SolidColorBrush BrushTextPause;
        private static readonly SolidColorBrush BrushTextTimePause;
        private static readonly SolidColorBrush BrushTextIdle;
        private static readonly SolidColorBrush BrushTextCue;
        private static readonly SolidColorBrush BrushTextMuted;
        private static readonly SolidColorBrush BrushTextLight;
        private static readonly SolidColorBrush BrushOledTimePlay;
        private static readonly SolidColorBrush BrushOledTimePause;
        private static readonly SolidColorBrush BrushOledTimeCue;
        private static readonly SolidColorBrush BrushOledTimeIdle;
        private static readonly SolidColorBrush BrushPadTimePlay;
        private static readonly SolidColorBrush BrushPadTimePause;
        private static readonly SolidColorBrush BrushPadTimeCue;
        private static readonly SolidColorBrush BrushPadTimePfl;
        private static readonly SolidColorBrush BrushPadTimeIdle;
        private static readonly SolidColorBrush BrushClipIdle;
        private static readonly SolidColorBrush BrushClipActive;
        private static readonly SolidColorBrush BrushBtnPauseBg;
        private static readonly SolidColorBrush BrushBtnPlayBg;
        private static readonly SolidColorBrush BrushBtnPlayBorder;
        private static readonly SolidColorBrush BrushKeyCapBg;
        private static readonly SolidColorBrush BrushKeyCapBorder;
        private static readonly SolidColorBrush BrushKeyCapText;
        private static readonly SolidColorBrush BrushKeyCapStopBorder;
        private static readonly SolidColorBrush BrushKeyCapStopText;
        private static readonly SolidColorBrush BrushKeyCapActiveBg;
        private static readonly SolidColorBrush BrushKeyCapActiveText;
        private static readonly SolidColorBrush BrushHintIdle;
        private static readonly SolidColorBrush BrushHintCapture;
        private static readonly SolidColorBrush BrushPflActiveBg;
        private static readonly SolidColorBrush BrushPflActiveBorder;
        private static readonly SolidColorBrush BrushPflActiveText;
        private static readonly SolidColorBrush BrushIconDark;
        private static readonly SolidColorBrush BrushIconDanger;
        private static readonly LinearGradientBrush BrushRunGreenBg;
        private static readonly LinearGradientBrush BrushRunRedBg;
        private static readonly LinearGradientBrush BrushOnAirBg;
        private static readonly LinearGradientBrush BrushMutedOnAirBg;
        private static readonly SolidColorBrush BrushOffAirBg;
        private static readonly LinearGradientBrush BrushLampPlayLitBg;
        private static readonly SolidColorBrush BrushLampPlayDimBg;
        private static readonly SolidColorBrush BrushLampPlayDimBorder;
        private static readonly SolidColorBrush BrushLampPlayDimFg;
        private static readonly LinearGradientBrush BrushLampPauseLitBg;
        private static readonly SolidColorBrush BrushLampPauseDimBg;
        private static readonly SolidColorBrush BrushLampPauseDimBorder;
        private static readonly SolidColorBrush BrushLampPauseDimFg;
        private static readonly LinearGradientBrush BrushLampStopLitBg;
        private static readonly SolidColorBrush BrushLampStopDimBg;
        private static readonly SolidColorBrush BrushLampStopDimBorder;
        private static readonly SolidColorBrush BrushLampStopDimFg;
        private static readonly SolidColorBrush BrushLampGreenGlow;
        private static readonly SolidColorBrush BrushLampAmberGlow;
        private static readonly SolidColorBrush BrushLampRedGlow;
        private static readonly LinearGradientBrush BrushPflLitBg;
        private static readonly SolidColorBrush BrushPflLitBorder;
        private static readonly SolidColorBrush BrushPflLitText;
        private static readonly SolidColorBrush BrushDuckLedIdleDot;
        private static readonly SolidColorBrush BrushDuckLedLitDot;
        private static readonly SolidColorBrush BrushDuckLedIdleBg;
        private static readonly SolidColorBrush BrushDuckLedLitBg;
        private static readonly SolidColorBrush BrushDuckLedIdleBorder;
        private static readonly SolidColorBrush BrushDuckLedLitBorder;
        private static readonly SolidColorBrush BrushDuckLedIdleText;
        private static readonly SolidColorBrush BrushDuckLedLitText;
        private static readonly SolidColorBrush BrushSlotIdleBadgeBg;
        private static readonly SolidColorBrush BrushSlotIdleBadgeBorder;
        private static readonly SolidColorBrush BrushSlotIdleBadgeText;
        private static readonly LinearGradientBrush BrushBannerSlateBg;
        private static readonly LinearGradientBrush BrushBannerAmberBg;
        private static readonly SolidColorBrush BrushClipDim;
        private static readonly SolidColorBrush BrushPeakIdle;
        private static readonly SolidColorBrush BrushPeakNormal;
        private static readonly SolidColorBrush BrushPeakWarn;
        private static readonly SolidColorBrush BrushPeakClip;
        private static readonly SolidColorBrush BrushRecDotDim;
        private static readonly LinearGradientBrush BrushHealthRunBg;
        private static readonly SolidColorBrush BrushHealthRunBorder;
        private static readonly SolidColorBrush BrushHealthRunDot;
        private static readonly SolidColorBrush BrushHealthRunTitle;
        private static readonly LinearGradientBrush BrushHealthStopBg;
        private static readonly SolidColorBrush BrushHealthStopBorder;
        private static readonly SolidColorBrush BrushHealthStopDot;
        private static readonly SolidColorBrush BrushHealthStopTitle;
        private static readonly LinearGradientBrush BrushHealthMuteBg;
        private static readonly SolidColorBrush BrushHealthMuteBorder;
        private static readonly SolidColorBrush BrushHealthMuteDot;
        private static readonly SolidColorBrush BrushHealthMuteTitle;
        private static readonly SolidColorBrush BrushRatePillRunBg;
        private static readonly SolidColorBrush BrushRatePillRunBorder;
        private static readonly SolidColorBrush BrushRatePillRunDot;
        private static readonly SolidColorBrush BrushRatePillRunText;
        private static readonly SolidColorBrush BrushRatePillStopBg;
        private static readonly SolidColorBrush BrushRatePillStopBorder;
        private static readonly SolidColorBrush BrushRatePillStopDot;
        private static readonly SolidColorBrush BrushRatePillStopText;
        private static readonly SolidColorBrush BrushRatePillMuteBg;
        private static readonly SolidColorBrush BrushRatePillMuteBorder;
        private static readonly SolidColorBrush BrushRatePillMuteDot;
        private static readonly SolidColorBrush BrushRatePillMuteText;
        private static readonly SolidColorBrush BrushFlowLedGreen;
        private static readonly SolidColorBrush BrushFlowLedAmber;
        private static readonly SolidColorBrush BrushFlowLedRed;
        private static readonly SolidColorBrush BrushFlowLedOff;
        private static readonly SolidColorBrush BrushFlowArrowOn;
        private static readonly SolidColorBrush BrushFlowArrowOff;
        private static readonly SolidColorBrush BrushMuteIconIdle;
        private static readonly SolidColorBrush BrushCueActiveBg;
        private static readonly SolidColorBrush BrushCueActiveBorder;
        private static readonly SolidColorBrush BrushCueActiveText;
        private static readonly SolidColorBrush BrushCueIdleIcon;
        private static readonly SolidColorBrush BrushIntroActiveBg;
        private static readonly SolidColorBrush BrushIntroActiveBorder;
        private static readonly SolidColorBrush BrushIntroActiveText;
        private static readonly SolidColorBrush BrushIntroIdleIcon;
        private static readonly SolidColorBrush BrushIntroRedBg;
        private static readonly SolidColorBrush BrushIntroRedBorder;
        private static readonly SolidColorBrush BrushIntroRedText;
        private static readonly SolidColorBrush BrushIntroAmberFlashBg;
        private static readonly SolidColorBrush BrushIntroAmberBorder;
        private static readonly SolidColorBrush BrushIntroAmberFlashText;
        private static readonly SolidColorBrush BrushIntroNormalBg;
        private static readonly SolidColorBrush BrushIntroNormalText;
        private static readonly SolidColorBrush BrushClockFrameIdle;
        private static readonly SolidColorBrush BrushClockFrameAlert;
        private static readonly SolidColorBrush BrushClockWeekdayIdle;
        private static readonly SolidColorBrush BrushClockWeekdayAlert;
        private static readonly SolidColorBrush BrushAutoBarBorderIdle;
        private static readonly SolidColorBrush BrushAutoBarBorderOn;
        private static readonly SolidColorBrush BrushAutoBarBorderAir;
        private static readonly SolidColorBrush BrushAutoPillOffBg;
        private static readonly SolidColorBrush BrushAutoPillOffBorder;
        private static readonly SolidColorBrush BrushAutoPillOffText;
        private static readonly SolidColorBrush BrushAutoPillOnBg;
        private static readonly SolidColorBrush BrushAutoPillOnBorder;
        private static readonly SolidColorBrush BrushAutoPillOnText;
        private static readonly SolidColorBrush BrushAutoPillAirBg;
        private static readonly SolidColorBrush BrushAutoPillAirBorder;
        private static readonly SolidColorBrush BrushAutoPillAirText;
        private static readonly SolidColorBrush BrushAutoDotOff;
        private static readonly SolidColorBrush BrushAutoDotOn;
        private static readonly SolidColorBrush BrushAutoDotAir;
        private static readonly SolidColorBrush BrushAutoTextMuted;
        private static readonly SolidColorBrush BrushAutoTextOn;
        private static readonly SolidColorBrush BrushAutoTextAir;
        private static readonly SolidColorBrush BrushBeepOff;
        private static readonly SolidColorBrush BrushBeepGreen;
        private static readonly SolidColorBrush BrushBeepAmber;
        private static readonly SolidColorBrush BrushAutoProgIdle;
        private static readonly SolidColorBrush BrushAutoProgOn;
        private static readonly SolidColorBrush BrushAutoProgAir;
        private static readonly SolidColorBrush BrushVoiceBankEmptyBg;
        private static readonly SolidColorBrush BrushVoiceBankEmptyBorder;
        private static readonly SolidColorBrush BrushVoiceBankEmptyFg;
        private static readonly SolidColorBrush BrushVoiceBankPartBg;
        private static readonly SolidColorBrush BrushVoiceBankPartBorder;
        private static readonly SolidColorBrush BrushVoiceBankPartFg;
        private static readonly SolidColorBrush BrushVoiceBankFullBg;
        private static readonly SolidColorBrush BrushVoiceBankFullBorder;
        private static readonly SolidColorBrush BrushVoiceBankFullFg;
        private static readonly SolidColorBrush BrushAutoNextActiveBg;
        private static readonly SolidColorBrush BrushAutoNextActiveBorder;
        private static readonly SolidColorBrush BrushAutoNextActiveFg;
        private static readonly SolidColorBrush BrushAutoNextIdleBg;
        private static readonly SolidColorBrush BrushAutoNextIdleBorder;
        private static readonly SolidColorBrush BrushAutoNextIdleFg;
        private static readonly SolidColorBrush BrushQueueLitBg;
        private static readonly SolidColorBrush BrushQueueLitBorder;
        private static readonly SolidColorBrush BrushQueueLitText;
        private static readonly SolidColorBrush BrushQueueBadgeBg;
        private static readonly SolidColorBrush BrushQueueRowBg;
        private static readonly SolidColorBrush BrushQueueRowBorder;
        private static readonly SolidColorBrush BrushQueueRowFileBg;
        private static readonly SolidColorBrush BrushQueueRowFileBorder;
        private static readonly SolidColorBrush BrushQueueRowFileText;
        private static readonly SolidColorBrush BrushDragActiveLine;
        private static readonly SolidColorBrush BrushDragNoopLine;
        private static readonly SolidColorBrush BrushDragNoopTagBg;

        private static Color BlendColor(Color baseColor, Color tint, double amount)
        {
            byte r = (byte)Math.Round(baseColor.R * (1.0 - amount) + tint.R * amount);
            byte g = (byte)Math.Round(baseColor.G * (1.0 - amount) + tint.G * amount);
            byte b = (byte)Math.Round(baseColor.B * (1.0 - amount) + tint.B * amount);
            return Color.FromRgb(r, g, b);
        }

        static MainWindow()
        {
            Color ceramicBg = Color.FromRgb(255, 255, 255);
            Color ceramicBorder = Color.FromRgb(203, 213, 225);
            PadAccentBrushes = new SolidColorBrush[PadPalette.Length];
            PadIdleStripBrushes = new SolidColorBrush[PadPalette.Length];
            PadIdleBorderBrushes = new SolidColorBrush[PadPalette.Length];
            PadIdleBgBrushes = new SolidColorBrush[PadPalette.Length];
            PadPlayBgBrushes = new SolidColorBrush[PadPalette.Length];
            for (int i = 0; i < PadPalette.Length; i++)
            {
                PadAccentBrushes[i] = FreezeBrush(PadPalette[i]);
                PadIdleStripBrushes[i] = FreezeBrush(BlendColor(ceramicBorder, PadPalette[i], 0.35));
                PadIdleBorderBrushes[i] = FreezeBrush(ceramicBorder);
                PadIdleBgBrushes[i] = FreezeBrush(ceramicBg);
                PadPlayBgBrushes[i] = FreezeBrush(BlendColor(ceramicBg, PadPalette[i], 0.12));
            }
            BrushPadActivePlayBg = new LinearGradientBrush(
                new GradientStopCollection
                {
                    new GradientStop(Color.FromRgb(216, 251, 230), 0.0), // #D8FBE6 fresh luminous mint
                    new GradientStop(Color.FromRgb(238, 252, 244), 1.0)  // #EEFCF4
                }, new System.Windows.Point(0, 0), new System.Windows.Point(0, 1));
            BrushPadActivePlayBg.Freeze();
            BrushPadActivePlayBorder = FreezeBrush(Color.FromRgb(16, 185, 129));  // #10B981 crisp emerald frame
            BrushPadActiveTitle = FreezeBrush(Color.FromRgb(6, 78, 59));          // #064E3B deep forest ink
            BrushPadActivePlaySub = FreezeBrush(Color.FromRgb(6, 95, 70));        // #065F46 emerald meta
            BrushPadActivePlayState = FreezeBrush(Color.FromRgb(4, 120, 87));     // #047857 active status
            BrushPadActiveKeyBg = FreezeBrush(Color.FromRgb(4, 120, 87));         // #047857 dark broadcast green Num key
            BrushPadActiveKeyBorder = FreezeBrush(Color.FromRgb(6, 95, 70));      // #065F46
            BrushPadActiveKeyText = FreezeBrush(Color.FromRgb(255, 255, 255));    // #FFFFFF crisp white key label
            BrushTopGlassRim = FreezeBrush(Color.FromArgb(0x36, 0xFF, 0xFF, 0xFF));
            BrushOledCapsuleIdleBg = FreezeBrush(Color.FromRgb(248, 250, 252));   // #F8FAFC clean cool-white pill
            BrushOledCapsulePlayBg = FreezeBrush(Color.FromRgb(255, 255, 255));   // #FFFFFF pure white active pill
            BrushSfxFlashBg = FreezeBrush(Color.FromRgb(220, 252, 231));
            BrushSfxFlashBorder = FreezeBrush(Color.FromRgb(22, 163, 74));
            BrushSfxFlashText = FreezeBrush(Color.FromRgb(20, 83, 45));
            BrushPadPauseTitle = FreezeBrush(Color.FromRgb(120, 53, 15));         // #78350F
            BrushPadPflBg = FreezeBrush(Color.FromRgb(255, 247, 237));            // #FFF7ED
            BrushPadPflBorder = FreezeBrush(Color.FromRgb(234, 88, 12));          // #EA580C
            BrushPadPflTitle = FreezeBrush(Color.FromRgb(154, 52, 18));           // #9A3412
            BrushOledBorderIdle = FreezeBrush(Color.FromRgb(220, 227, 238));      // #DCE3EE light slate outline
            BrushOledBorderPlay = FreezeBrush(Color.FromRgb(110, 231, 183));      // #6EE7B7 crisp mint outline
            BrushOledBorderPause = FreezeBrush(Color.FromRgb(252, 211, 77));      // #FCD34D amber outline
            BrushOledBorderPfl = FreezeBrush(Color.FromRgb(253, 186, 116));       // #FDBA74 orange outline
            BrushPadEmptyStrip = FreezeBrush(Color.FromRgb(148, 163, 184));
            BrushPadIdleBg = FreezeBrush(Color.FromRgb(248, 250, 252));
            BrushPadIdleBorder = FreezeBrush(Color.FromRgb(203, 213, 225));
            BrushPadPlayBg = FreezeBrush(Color.FromRgb(220, 252, 231));
            BrushPadPauseBg = FreezeBrush(Color.FromRgb(254, 243, 199));
            BrushPadPauseBorder = FreezeBrush(Color.FromRgb(217, 119, 6));
            BrushTextPlay = FreezeBrush(Color.FromRgb(21, 128, 61));
            BrushTextPause = FreezeBrush(Color.FromRgb(180, 83, 9));
            BrushTextTimePause = FreezeBrush(Color.FromRgb(146, 64, 14));
            BrushTextIdle = FreezeBrush(Color.FromRgb(71, 85, 105));
            BrushTextCue = FreezeBrush(Color.FromRgb(3, 105, 161));
            BrushTextMuted = FreezeBrush(Color.FromRgb(71, 85, 105));
            BrushTextLight = FreezeBrush(Color.FromRgb(30, 41, 59));
            // Bright high-contrast brushes strictly for dark #181C24 OLED strips
            BrushOledTimePlay = FreezeBrush(Color.FromRgb(74, 222, 128));
            BrushOledTimePause = FreezeBrush(Color.FromRgb(253, 224, 71));
            BrushOledTimeCue = FreezeBrush(Color.FromRgb(125, 211, 252));
            BrushOledTimeIdle = FreezeBrush(Color.FromRgb(148, 163, 184));
            BrushPadTimePlay = FreezeBrush(Color.FromRgb(4, 120, 87));            // #047857 sharp emerald on white
            BrushPadTimePause = FreezeBrush(Color.FromRgb(146, 64, 14));          // #92400E warm amber on white
            BrushPadTimeCue = FreezeBrush(Color.FromRgb(2, 132, 199));            // #0284C7 sky blue on white
            BrushPadTimePfl = FreezeBrush(Color.FromRgb(194, 65, 12));            // #C2410C orange on white
            BrushPadTimeIdle = FreezeBrush(Color.FromRgb(71, 85, 105));           // #475569 slate on white
            BrushClipIdle = FreezeBrush(Color.FromRgb(71, 85, 105));
            BrushClipActive = FreezeBrush(Color.FromRgb(239, 68, 68));
            BrushBtnPauseBg = FreezeBrush(Color.FromRgb(245, 158, 11));
            BrushBtnPlayBg = FreezeBrush(Color.FromRgb(22, 163, 74));
            BrushBtnPlayBorder = FreezeBrush(Color.FromRgb(20, 83, 45));
            BrushKeyCapBg = FreezeBrush(Color.FromRgb(238, 242, 247));
            BrushKeyCapBorder = FreezeBrush(Color.FromRgb(203, 213, 225));
            BrushKeyCapText = FreezeBrush(Color.FromRgb(51, 65, 85));
            BrushKeyCapStopBorder = FreezeBrush(Color.FromRgb(220, 38, 38));
            BrushKeyCapStopText = FreezeBrush(Color.FromRgb(185, 28, 28));
            BrushKeyCapActiveBg = FreezeBrush(Color.FromRgb(254, 243, 199));
            BrushKeyCapActiveText = FreezeBrush(Color.FromRgb(146, 64, 14));
            BrushHintIdle = FreezeBrush(Color.FromRgb(100, 116, 139));
            BrushHintCapture = FreezeBrush(Color.FromRgb(180, 83, 9));
            BrushPflActiveBg = FreezeBrush(Color.FromRgb(224, 242, 254));
            BrushPflActiveBorder = FreezeBrush(Color.FromRgb(2, 132, 199));
            BrushPflActiveText = FreezeBrush(Color.FromRgb(3, 105, 161));
            BrushIconDark = FreezeBrush(Color.FromRgb(59, 81, 112));
            BrushIconDanger = FreezeBrush(Color.FromRgb(220, 38, 38));
            BrushClipDim = FreezeBrush(Color.FromRgb(107, 58, 58));

            BrushRunGreenBg = new LinearGradientBrush(
                new GradientStopCollection
                {
                    new GradientStop(Color.FromRgb(34, 197, 94), 0.0),
                    new GradientStop(Color.FromRgb(22, 163, 74), 0.55),
                    new GradientStop(Color.FromRgb(21, 128, 61), 1.0)
                }, new System.Windows.Point(0, 0), new System.Windows.Point(0, 1));
            BrushRunGreenBg.Freeze();

            BrushRunRedBg = new LinearGradientBrush(
                new GradientStopCollection
                {
                    new GradientStop(Color.FromRgb(239, 68, 68), 0.0),
                    new GradientStop(Color.FromRgb(220, 38, 38), 0.55),
                    new GradientStop(Color.FromRgb(185, 28, 28), 1.0)
                }, new System.Windows.Point(0, 0), new System.Windows.Point(0, 1));
            BrushRunRedBg.Freeze();

            BrushOnAirBg = new LinearGradientBrush(
                new GradientStopCollection
                {
                    new GradientStop(Color.FromRgb(30, 126, 72), 0.0),
                    new GradientStop(Color.FromRgb(21, 93, 53), 1.0)
                }, new System.Windows.Point(0, 0), new System.Windows.Point(0, 1));
            BrushOnAirBg.Freeze();

            BrushMutedOnAirBg = new LinearGradientBrush(
                new GradientStopCollection
                {
                    new GradientStop(Color.FromRgb(239, 68, 68), 0.0),
                    new GradientStop(Color.FromRgb(185, 28, 28), 1.0)
                }, new System.Windows.Point(0, 0), new System.Windows.Point(0, 1));
            BrushMutedOnAirBg.Freeze();

            BrushOffAirBg = FreezeBrush(Color.FromRgb(43, 52, 68));

            BrushLampPlayLitBg = BrushRunGreenBg;
            BrushLampPlayDimBg = FreezeBrush(Color.FromRgb(232, 241, 236));
            BrushLampPlayDimBorder = FreezeBrush(Color.FromRgb(180, 204, 190));
            BrushLampPlayDimFg = FreezeBrush(Color.FromRgb(46, 98, 66));

            BrushLampPauseLitBg = new LinearGradientBrush(
                new GradientStopCollection
                {
                    new GradientStop(Color.FromRgb(251, 191, 36), 0.0),
                    new GradientStop(Color.FromRgb(245, 158, 11), 0.55),
                    new GradientStop(Color.FromRgb(217, 119, 6), 1.0)
                }, new System.Windows.Point(0, 0), new System.Windows.Point(0, 1));
            BrushLampPauseLitBg.Freeze();
            BrushLampPauseDimBg = FreezeBrush(Color.FromRgb(244, 240, 232));
            BrushLampPauseDimBorder = FreezeBrush(Color.FromRgb(214, 199, 174));
            BrushLampPauseDimFg = FreezeBrush(Color.FromRgb(120, 86, 36));

            BrushLampStopLitBg = BrushRunRedBg;
            BrushLampStopDimBg = FreezeBrush(Color.FromRgb(245, 236, 236));
            BrushLampStopDimBorder = FreezeBrush(Color.FromRgb(216, 184, 184));
            BrushLampStopDimFg = FreezeBrush(Color.FromRgb(136, 52, 52));

            BrushLampGreenGlow = FreezeBrush(Color.FromRgb(34, 197, 94));
            BrushLampAmberGlow = FreezeBrush(Color.FromRgb(245, 158, 11));
            BrushLampRedGlow = FreezeBrush(Color.FromRgb(239, 68, 68));

            BrushPflLitBg = new LinearGradientBrush(
                new GradientStopCollection
                {
                    new GradientStop(Color.FromRgb(254, 243, 199), 0.0),
                    new GradientStop(Color.FromRgb(253, 224, 71), 1.0)
                }, new System.Windows.Point(0, 0), new System.Windows.Point(0, 1));
            BrushPflLitBg.Freeze();
            BrushPflLitBorder = FreezeBrush(Color.FromRgb(217, 119, 6));
            BrushPflLitText = FreezeBrush(Color.FromRgb(120, 53, 15));

            BrushDuckLedIdleDot = FreezeBrush(Color.FromRgb(148, 163, 184));
            BrushDuckLedLitDot = FreezeBrush(Color.FromRgb(245, 158, 11));
            BrushDuckLedIdleBg = FreezeBrush(Color.FromRgb(226, 232, 240));
            BrushDuckLedLitBg = FreezeBrush(Color.FromRgb(254, 243, 199));
            BrushDuckLedIdleBorder = FreezeBrush(Color.FromRgb(203, 213, 225));
            BrushDuckLedLitBorder = FreezeBrush(Color.FromRgb(217, 119, 6));
            BrushDuckLedIdleText = FreezeBrush(Color.FromRgb(100, 116, 139));
            BrushDuckLedLitText = FreezeBrush(Color.FromRgb(146, 64, 14));

            BrushSlotIdleBadgeBg = FreezeBrush(Color.FromRgb(226, 232, 240));
            BrushSlotIdleBadgeBorder = FreezeBrush(Color.FromRgb(203, 213, 225));
            BrushSlotIdleBadgeText = FreezeBrush(Color.FromRgb(51, 65, 85));

            BrushBannerSlateBg = new LinearGradientBrush(
                new GradientStopCollection
                {
                    new GradientStop(Color.FromRgb(71, 85, 105), 0.0),
                    new GradientStop(Color.FromRgb(53, 64, 82), 1.0)
                }, new System.Windows.Point(0, 0), new System.Windows.Point(0, 1));
            BrushBannerSlateBg.Freeze();

            BrushBannerAmberBg = new LinearGradientBrush(
                new GradientStopCollection
                {
                    new GradientStop(Color.FromRgb(146, 64, 14), 0.0),
                    new GradientStop(Color.FromRgb(113, 47, 10), 1.0)
                }, new System.Windows.Point(0, 0), new System.Windows.Point(0, 1));
            BrushBannerAmberBg.Freeze();

            BrushPeakIdle = FreezeBrush(Color.FromRgb(100, 116, 139));
            BrushPeakNormal = FreezeBrush(Color.FromRgb(22, 163, 74));
            BrushPeakWarn = FreezeBrush(Color.FromRgb(217, 119, 6));
            BrushPeakClip = FreezeBrush(Color.FromRgb(220, 38, 38));
            BrushRecDotDim = FreezeBrush(Color.FromRgb(185, 28, 28));

            BrushHealthRunBg = new LinearGradientBrush(
                new GradientStopCollection
                {
                    new GradientStop(Color.FromRgb(47, 133, 90), 0.0),  // #2F855A rich deep jade
                    new GradientStop(Color.FromRgb(34, 104, 70), 0.55), // #226846
                    new GradientStop(Color.FromRgb(25, 78, 53), 1.0)    // #194E35
                }, new System.Windows.Point(0, 0), new System.Windows.Point(0, 1));
            BrushHealthRunBg.Freeze();
            BrushHealthRunBorder = FreezeBrush(Color.FromRgb(20, 61, 41));
            BrushHealthRunDot = FreezeBrush(Color.FromRgb(74, 222, 128));
            BrushHealthRunTitle = FreezeBrush(Color.FromRgb(255, 255, 255));

            BrushHealthStopBg = new LinearGradientBrush(
                new GradientStopCollection
                {
                    new GradientStop(Color.FromRgb(226, 232, 240), 0.0),
                    new GradientStop(Color.FromRgb(213, 222, 233), 1.0)
                }, new System.Windows.Point(0, 0), new System.Windows.Point(0, 1));
            BrushHealthStopBg.Freeze();
            BrushHealthStopBorder = FreezeBrush(Color.FromRgb(181, 194, 212));
            BrushHealthStopDot = FreezeBrush(Color.FromRgb(100, 116, 139));
            BrushHealthStopTitle = FreezeBrush(Color.FromRgb(71, 85, 105));

            BrushHealthMuteBg = new LinearGradientBrush(
                new GradientStopCollection
                {
                    new GradientStop(Color.FromRgb(220, 38, 38), 0.0),
                    new GradientStop(Color.FromRgb(153, 27, 27), 1.0)
                }, new System.Windows.Point(0, 0), new System.Windows.Point(0, 1));
            BrushHealthMuteBg.Freeze();
            BrushHealthMuteBorder = FreezeBrush(Color.FromRgb(127, 29, 29));
            BrushHealthMuteDot = FreezeBrush(Color.FromRgb(254, 202, 202));
            BrushHealthMuteTitle = FreezeBrush(Color.FromRgb(255, 255, 255));

            BrushRatePillRunBg = FreezeBrush(Color.FromRgb(236, 253, 245));     // #ECFDF5
            BrushRatePillRunBorder = FreezeBrush(Color.FromRgb(134, 239, 172)); // #86EFAC
            BrushRatePillRunDot = FreezeBrush(Color.FromRgb(22, 163, 74));      // #16A34A
            BrushRatePillRunText = FreezeBrush(Color.FromRgb(21, 128, 61));     // #15803D

            BrushRatePillStopBg = FreezeBrush(Color.FromRgb(241, 245, 249));     // #F1F5F9
            BrushRatePillStopBorder = FreezeBrush(Color.FromRgb(203, 213, 225)); // #CBD5E1
            BrushRatePillStopDot = FreezeBrush(Color.FromRgb(100, 116, 139));    // #64748B
            BrushRatePillStopText = FreezeBrush(Color.FromRgb(71, 85, 105));     // #475569

            BrushRatePillMuteBg = FreezeBrush(Color.FromRgb(254, 242, 242));     // #FEF2F2
            BrushRatePillMuteBorder = FreezeBrush(Color.FromRgb(252, 165, 165)); // #FCA5A5
            BrushRatePillMuteDot = FreezeBrush(Color.FromRgb(220, 38, 38));      // #DC2626
            BrushRatePillMuteText = FreezeBrush(Color.FromRgb(185, 28, 28));     // #B91C1C

            BrushFlowLedGreen = FreezeBrush(Color.FromRgb(74, 222, 128));
            BrushFlowLedAmber = FreezeBrush(Color.FromRgb(251, 191, 36));
            BrushFlowLedRed = FreezeBrush(Color.FromRgb(239, 68, 68));
            BrushFlowLedOff = FreezeBrush(Color.FromRgb(100, 116, 139));
            BrushFlowArrowOn = FreezeBrush(Color.FromRgb(22, 163, 74));
            BrushFlowArrowOff = FreezeBrush(Color.FromRgb(148, 163, 184));
            BrushMuteIconIdle = FreezeBrush(Color.FromRgb(252, 165, 165));
            BrushCueActiveBg = FreezeBrush(Color.FromRgb(224, 242, 254));
            BrushCueActiveBorder = FreezeBrush(Color.FromRgb(2, 132, 199));
            BrushCueActiveText = FreezeBrush(Color.FromRgb(3, 105, 161));
            BrushCueIdleIcon = FreezeBrush(Color.FromRgb(2, 132, 199));
            BrushIntroActiveBg = FreezeBrush(Color.FromRgb(254, 243, 199));
            BrushIntroActiveBorder = FreezeBrush(Color.FromRgb(217, 119, 6));
            BrushIntroActiveText = FreezeBrush(Color.FromRgb(180, 83, 9));
            BrushIntroIdleIcon = FreezeBrush(Color.FromRgb(217, 119, 6));
            BrushQueueLitBg = FreezeBrush(Color.FromRgb(239, 246, 255));
            BrushQueueLitBorder = FreezeBrush(Color.FromRgb(59, 130, 246));
            BrushQueueLitText = FreezeBrush(Color.FromRgb(29, 78, 216));
            BrushQueueBadgeBg = FreezeBrush(Color.FromRgb(37, 99, 235));
            BrushQueueRowBg = FreezeBrush(Color.FromRgb(248, 250, 252));
            BrushQueueRowBorder = FreezeBrush(Color.FromRgb(220, 227, 237));
            BrushQueueRowFileBg = FreezeBrush(Color.FromRgb(236, 253, 245));
            BrushQueueRowFileBorder = FreezeBrush(Color.FromRgb(134, 239, 172));
            BrushQueueRowFileText = FreezeBrush(Color.FromRgb(22, 101, 52));
            BrushDragActiveLine = FreezeBrush(Color.FromRgb(37, 99, 235));
            BrushDragNoopLine = FreezeBrush(Color.FromRgb(100, 116, 139));
            BrushDragNoopTagBg = FreezeBrush(Color.FromRgb(71, 85, 105));
            BrushIntroRedBg = FreezeBrush(Color.FromRgb(127, 29, 29));
            BrushIntroRedBorder = FreezeBrush(Color.FromRgb(239, 68, 68));
            BrushIntroRedText = FreezeBrush(Color.FromRgb(254, 202, 202));
            BrushIntroAmberFlashBg = FreezeBrush(Color.FromRgb(120, 53, 15));
            BrushIntroAmberBorder = FreezeBrush(Color.FromRgb(245, 158, 11));
            BrushIntroAmberFlashText = FreezeBrush(Color.FromRgb(253, 224, 71));
            BrushIntroNormalBg = FreezeBrush(Color.FromRgb(69, 26, 3));
            BrushIntroNormalText = FreezeBrush(Color.FromRgb(252, 211, 77));
            BrushClockFrameIdle = FreezeBrush(Color.FromRgb(51, 65, 85));       // #334155
            BrushClockFrameAlert = FreezeBrush(Color.FromRgb(245, 158, 11));    // #F59E0B
            BrushClockWeekdayIdle = FreezeBrush(Color.FromRgb(203, 213, 225));  // #CBD5E1
            BrushClockWeekdayAlert = FreezeBrush(Color.FromRgb(253, 224, 71));  // #FDE047
            BrushAutoBarBorderIdle = FreezeBrush(Color.FromRgb(51, 65, 85));
            BrushAutoBarBorderOn = FreezeBrush(Color.FromRgb(22, 163, 74));
            BrushAutoBarBorderAir = FreezeBrush(Color.FromRgb(245, 158, 11));
            BrushAutoPillOffBg = FreezeBrush(Color.FromRgb(30, 41, 59));
            BrushAutoPillOffBorder = FreezeBrush(Color.FromRgb(71, 85, 105));
            BrushAutoPillOffText = FreezeBrush(Color.FromRgb(203, 213, 225));
            BrushAutoPillOnBg = FreezeBrush(Color.FromRgb(20, 83, 45));
            BrushAutoPillOnBorder = FreezeBrush(Color.FromRgb(34, 197, 94));
            BrushAutoPillOnText = FreezeBrush(Color.FromRgb(187, 247, 208));
            BrushAutoPillAirBg = FreezeBrush(Color.FromRgb(217, 119, 6));
            BrushAutoPillAirBorder = FreezeBrush(Color.FromRgb(251, 191, 36));
            BrushAutoPillAirText = FreezeBrush(Color.FromRgb(28, 25, 23));
            BrushAutoDotOff = FreezeBrush(Color.FromRgb(100, 116, 139));
            BrushAutoDotOn = FreezeBrush(Color.FromRgb(74, 222, 128));
            BrushAutoDotAir = FreezeBrush(Color.FromRgb(220, 38, 38));
            BrushAutoTextMuted = FreezeBrush(Color.FromRgb(148, 163, 184));
            BrushAutoTextOn = FreezeBrush(Color.FromRgb(226, 232, 240));
            BrushAutoTextAir = FreezeBrush(Color.FromRgb(253, 230, 138));
            BrushBeepOff = FreezeBrush(Color.FromRgb(51, 65, 85));
            BrushBeepGreen = FreezeBrush(Color.FromRgb(74, 222, 128));
            BrushBeepAmber = FreezeBrush(Color.FromRgb(251, 191, 36));
            BrushAutoProgIdle = FreezeBrush(Color.FromRgb(51, 65, 85));
            BrushAutoProgOn = FreezeBrush(Color.FromRgb(34, 197, 94));
            BrushAutoProgAir = FreezeBrush(Color.FromRgb(245, 158, 11));
            BrushVoiceBankEmptyBg = FreezeBrush(Color.FromRgb(20, 25, 35));
            BrushVoiceBankEmptyBorder = FreezeBrush(Color.FromRgb(51, 65, 85));
            BrushVoiceBankEmptyFg = FreezeBrush(Color.FromRgb(148, 163, 184));
            BrushVoiceBankPartBg = FreezeBrush(Color.FromRgb(43, 33, 18));
            BrushVoiceBankPartBorder = FreezeBrush(Color.FromRgb(180, 83, 9));
            BrushVoiceBankPartFg = FreezeBrush(Color.FromRgb(252, 211, 77));
            BrushVoiceBankFullBg = FreezeBrush(Color.FromRgb(20, 51, 34));
            BrushVoiceBankFullBorder = FreezeBrush(Color.FromRgb(22, 163, 74));
            BrushVoiceBankFullFg = FreezeBrush(Color.FromRgb(134, 239, 172));
            BrushAutoNextActiveBg = FreezeBrush(Color.FromRgb(22, 51, 68));
            BrushAutoNextActiveBorder = FreezeBrush(Color.FromRgb(14, 165, 233));
            BrushAutoNextActiveFg = FreezeBrush(Color.FromRgb(125, 211, 252));
            BrushAutoNextIdleBg = FreezeBrush(Color.FromRgb(42, 51, 70));
            BrushAutoNextIdleBorder = FreezeBrush(Color.FromRgb(71, 85, 105));
            BrushAutoNextIdleFg = FreezeBrush(Color.FromRgb(203, 213, 225));
        }

        private static System.Windows.Shapes.Path CreateVectorIcon(string pathData, System.Windows.Media.Brush stroke, double size, double thickness = 1.6)
        {
            return new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(pathData),
                Stroke = stroke,
                StrokeThickness = thickness,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                Stretch = Stretch.Uniform,
                Width = size,
                Height = size,
                SnapsToDevicePixels = false,
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        private static FrameworkElement CreateHeadphoneIcon(System.Windows.Media.Brush brush,
            out System.Windows.Shapes.Path archPath, out System.Windows.Shapes.Path cupsPath)
        {
            // Minimalist rounded broadcast headphone silhouette matching reference:
            // clean semicircular headband arch + two solid rounded earcup pills.
            var canvas = new Canvas { Width = 16, Height = 16, SnapsToDevicePixels = false };

            archPath = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 2.8,10.8 V 8.3 A 5.2,5.2 0 0 1 13.2,8.3 V 10.8"),
                Stroke = brush,
                StrokeThickness = 1.75,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                SnapsToDevicePixels = false
            };

            var cupsGeo = new GeometryGroup();
            cupsGeo.Children.Add(new RectangleGeometry(new Rect(1.5, 9.2, 3.0, 5.4), 1.4, 1.4));
            cupsGeo.Children.Add(new RectangleGeometry(new Rect(11.5, 9.2, 3.0, 5.4), 1.4, 1.4));
            cupsGeo.Freeze();

            cupsPath = new System.Windows.Shapes.Path
            {
                Data = cupsGeo,
                Fill = brush,
                Stroke = null,
                SnapsToDevicePixels = false
            };

            canvas.Children.Add(archPath);
            canvas.Children.Add(cupsPath);

            return new Viewbox
            {
                Width = 13.5,
                Height = 13.5,
                Stretch = Stretch.Uniform,
                VerticalAlignment = VerticalAlignment.Center,
                Child = canvas
            };
        }

        private static FrameworkElement CreateSwapArrowsIcon(System.Windows.Media.Brush brush)
        {
            // Graceful rounded-corner clockwise loop exchange arrows matching reference close-up
            var canvas = new Canvas { Width = 16, Height = 16, SnapsToDevicePixels = false };

            var loops = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 2.6,8.0 V 6.2 A 2.2,2.2 0 0 1 4.8,4.0 H 11.0 M 13.4,8.0 V 9.8 A 2.2,2.2 0 0 1 11.2,12.0 H 5.0"),
                Stroke = brush,
                StrokeThickness = 1.65,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                SnapsToDevicePixels = false
            };

            var heads = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 10.6,1.6 L 14.4,4.0 L 10.6,6.4 Z M 5.4,9.6 L 1.6,12.0 L 5.4,14.4 Z"),
                Fill = brush,
                Stroke = null,
                SnapsToDevicePixels = false
            };

            canvas.Children.Add(loops);
            canvas.Children.Add(heads);

            return new Viewbox
            {
                Width = 14,
                Height = 14,
                Stretch = Stretch.Uniform,
                VerticalAlignment = VerticalAlignment.Center,
                Child = canvas
            };
        }

        private static System.Windows.Shapes.Path CreateCloseCrossIcon(System.Windows.Media.Brush stroke)
        {
            return CreateVectorIcon("M4,4 L12,12 M12,4 L4,12", stroke, 9.5, 1.8);
        }

        private static SolidColorBrush FreezeBrush(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        private static readonly string[] AudioExtensions = { ".mp3", ".wav", ".flac", ".m4a", ".aac", ".wma", ".ogg", ".mp4" };
        private const int WaveformPeakCount = 128;
        private const double PadHeight = 96.0;
        private const double MinPadHeight = 92.0;
        private const double PadGap = 6.0;
        private double _currentPadHeight = PadHeight;
        private double CurrentPadPitch { get { return _currentPadHeight + PadGap; } }
        private const double BaseWindowWidth = 1320.0;
        private const double BaseWindowHeight = 880.0;
        private const double BaseLeftColWidth = 612.0;
        private const double MaxLeftColWidth = 656.0;
        private const double MaxUiScale = 1.60;
        private double _currentUiScale = 1.0;
        private WindowState _lastNonMinimizedState = WindowState.Normal;
        private int _lastClockSecond = -1;
        private int _clipMicHoldTicks;
        private int _clipMusicHoldTicks;
        private int _clipOutHoldTicks;
        private double _smoothedOutPeak;
        private int _lastHistorySlot = -1;
        private DateTime _lastHistoryTime = DateTime.MinValue;
        private int _pflActiveSlot = -1;
        private int _lastPflPosMs;

        private const int WM_GETMINMAXINFO = 0x0024;
        private const int WM_ENTERSIZEMOVE = 0x0231;
        private const int WM_EXITSIZEMOVE = 0x0232;
        private const uint MONITOR_DEFAULTTONEAREST = 0x00000002;
        private bool _isInSizeMoveLoop;
        private bool _pendingViewportSnapAfterSizeMove;
        private int _lastLampStateKey = -1;
        private bool _isAudioRoutingInline;
        private bool _isExtLoopbackGlassMode;
        private bool? _extLoopbackPanelIsDark;
        private bool? _audioRoutingBodyIsDark;
        private bool _isExtLoopbackPflOnly;

        [StructLayout(LayoutKind.Sequential)]
        private struct WIN32_POINT { public int x; public int y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct WIN32_RECT { public int Left; public int Top; public int Right; public int Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct WIN32_MINMAXINFO
        {
            public WIN32_POINT ptReserved;
            public WIN32_POINT ptMaxSize;
            public WIN32_POINT ptMaxPosition;
            public WIN32_POINT ptMinTrackSize;
            public WIN32_POINT ptMaxTrackSize;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct WIN32_MONITORINFO
        {
            public int cbSize;
            public WIN32_RECT rcMonitor;
            public WIN32_RECT rcWork;
            public uint dwFlags;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref WIN32_MONITORINFO lpmi);

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            var source = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
            if (source != null)
            {
                source.AddHook(WndProc);
            }
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_ENTERSIZEMOVE)
            {
                _isInSizeMoveLoop = true;
            }
            else if (msg == WM_EXITSIZEMOVE)
            {
                _isInSizeMoveLoop = false;
                UpdateResponsiveScaleAndLayout();
                if (_pendingViewportSnapAfterSizeMove)
                {
                    _pendingViewportSnapAfterSizeMove = false;
                    UpdateSongPadsViewportSnap();
                }
            }
            else if (msg == WM_GETMINMAXINFO && lParam != IntPtr.Zero)
            {
                IntPtr monitor = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
                if (monitor != IntPtr.Zero)
                {
                    var mi = new WIN32_MONITORINFO { cbSize = Marshal.SizeOf(typeof(WIN32_MONITORINFO)) };
                    if (GetMonitorInfo(monitor, ref mi))
                    {
                        var mmi = (WIN32_MINMAXINFO)Marshal.PtrToStructure(lParam, typeof(WIN32_MINMAXINFO));
                        mmi.ptMaxPosition.x = mi.rcWork.Left - mi.rcMonitor.Left;
                        mmi.ptMaxPosition.y = mi.rcWork.Top - mi.rcMonitor.Top;
                        mmi.ptMaxSize.x = mi.rcWork.Right - mi.rcWork.Left;
                        mmi.ptMaxSize.y = mi.rcWork.Bottom - mi.rcWork.Top;
                        var src = PresentationSource.FromVisual(this);
                        double dpiX = (src != null && src.CompositionTarget != null) ? src.CompositionTarget.TransformToDevice.M11 : 1.0;
                        double dpiY = (src != null && src.CompositionTarget != null) ? src.CompositionTarget.TransformToDevice.M22 : 1.0;
                        mmi.ptMinTrackSize.x = (int)Math.Ceiling(MinWidth * dpiX);
                        mmi.ptMinTrackSize.y = (int)Math.Ceiling(MinHeight * dpiY);
                        Marshal.StructureToPtr(mmi, lParam, true);
                        handled = true;
                    }
                }
            }
            return IntPtr.Zero;
        }
        private readonly SemaphoreSlim _waveformSemaphore = new SemaphoreSlim(2);
        private readonly SemaphoreSlim _loudnessSemaphore = new SemaphoreSlim(1);
        private readonly Dictionary<int, byte[]> _waveformCache = new Dictionary<int, byte[]>();
        private readonly Dictionary<int, System.Windows.Controls.Button> _sfxButtonsByTag = new Dictionary<int, System.Windows.Controls.Button>();
        private int _lastSfxActiveTag = -1;
        private int _liveTrimPreviewSlot = -1;
        private double _liveTrimPreviewStartRatio;
        private double _liveTrimPreviewEndRatio = 1.0;
        private bool _isRecordingActive;
        private string _currentRecordingPath = string.Empty;
        private int _playInstanceId;
        private int _autoAdvancedPlayId = -1;
        private bool _autoAdvanceOnEofPending;
        private int _eofNextSlotToPlay = -1;
        private int _blinkTick;

        private AppSettings _settings;
        private GlobalHotkeyManager _hotkeys;
        private DispatcherTimer _meterTimer;
        private DispatcherTimer _toastTimer;
        private NotifyIcon _trayIcon;
        private EqWindow _eqWindow;

        private bool _isInitializing = true;
        private bool _isRunning;
        private bool _isCoughMuted;
        private bool _isMasterMuted;
        private bool _isSettingMuteMode;
        private int _lastRoutingPopupClosedTick;
        private MixMode _preMuteMixMode = MixMode.MicAndMusic;
        private bool _lastIsFadingOut;
        private bool _allowExit;
        private UpdateReleaseInfo _latestUpdateInfo;
        private bool _isCheckingUpdate;
        private UpdateWindow _updateWindow;
        private bool _isInstallingVbCable;
        private NoticeActionKind _noticeAction = NoticeActionKind.None;

        private bool _weSwitchedDefaultMic;
        private string _originalDefaultMicId = string.Empty;
        private string _originalDefaultMicName = string.Empty;
        private string _lastObservedDefaultMicId = string.Empty;
        private int _defaultMicPollTicks;
        private int _extVolSyncTicks;
        private float _lastDuckGain = 1.0f;
        private float _lastSyncedExtVol = -1.0f;

        private uint _activeEngineTargetPid;
        private MusicSourceMode _activeEngineSourceMode = MusicSourceMode.None;
        private int _watchdogTickCount;
        private int _lastActiveSlot = -1;
        private int _lastDeckNativeSlot = -1; // >=0 song slot, -2 time signal, -3 folder track, -1 idle
        private bool _wasSpecialSlotPlaying;
        private int _lastPlayedSlot = -1;
        private bool _lastDeckPaused;
        private bool _lastDeckDuckAutoPaused;
        private int _lastDeckPosMs;
        private int _lastDeckDurMs;

        // v4.0 Broadcast Automation & Hourly Time Signal state machine
        private const int SpecialSlotTimeSignal = -2;
        private const int SpecialSlotFolderTrack = -3;
        private const int SpecialSlotQueueFile = -4;
        private sealed class PlayQueueItem
        {
            public int SlotIndex = -1; // >=0 means linked to a song slot; -1 means standalone local file
            public string FilePath = string.Empty;
            public string DisplayName = string.Empty;
            public int DurationMs;
        }
        private readonly List<PlayQueueItem> _playQueue = new List<PlayQueueItem>();
        private int _preQueueDeckPlayMode = 1; // 0=SingleStop, 1=SingleLoop, 2=ListAuto
        private bool _isProgrammaticPlayModeChange;
        private bool _restorePlayQueueTriggerOnMouseUp;
        private bool _restoreRoutingTriggerOnMouseUp;
        private bool _restoreHistoryTriggerOnMouseUp;

        // Main song-pad drag-reorder state
        private int _padDragSourceSlot = -1;
        private System.Windows.Point _padDragStartPt;
        private bool _isPadDragging;
        private bool _padDragJustCompleted;
        private int _padDragTargetDestSlot = -1;
        private int _padDragTargetGapIdx = -1;
        private DispatcherTimer _padDragAutoScrollTimer;

        // PlayQueuePopup row drag-reorder state
        private int _queueDragSourceIdx = -1;
        private System.Windows.Point _queueDragStartPt;
        private bool _isQueueDragging;
        private int _queueDragTargetGapIdx = -1;
        private int _queueDragTargetDestIdx = -1;
        private DispatcherTimer _queueDragAutoScrollTimer;
        private string _activeQueueFilePath = string.Empty;
        private string _activeQueueTrackName = string.Empty;
        private int _activeQueueFileDurMs;
        private int _activeQueueFileInstanceId;
        private int _activeQueueFileCrossfadedId = -1;
        private bool _queueFileAdvancePending;
        private enum AutoBroadcastPhase { Idle, PreparingTimeSignal, AiringTimeSignal, BreathingGap, PlayingProgramQueue }
        private AutoBroadcastPhase _autoPhase = AutoBroadcastPhase.Idle;
        private int _autoTargetHour;
        private string _autoLastTriggeredHourKey = string.Empty;
        private DateTime _autoGapEndUtc = DateTime.MinValue;
        private int _autoQueueCursor = -1;
        private string _autoActiveFolderPath = string.Empty;
        private string _autoActiveFolderTrackName = string.Empty;
        private int _autoFolderDurMs;
        private int _autoFolderTrackCount;
        private bool _autoFolderAdvancePending;
        private int _autoFolderInstanceId;
        private int _autoFolderCrossfadedId = -1;
        private int _auditionGen;
        private int _autoPrepGen;
        private sealed class BroadcastClipStep
        {
            public string FilePath;
            public string StageLabel;
            public string NowPlayingText;
        }
        private readonly Queue<BroadcastClipStep> _autoPendingBroadcastSteps = new Queue<BroadcastClipStep>();
        private string _autoCurrentClipStageLabel = string.Empty;
        private string _autoCurrentClipNowPlaying = string.Empty;
        private const int SequentialBreathGapMs = 120;
        private enum PendingTransitionKind { Slot, AutoNextProgramTrack, PlayQueueNext }
        private sealed class PendingDeckTransition
        {
            public PendingTransitionKind Kind;
            public int SlotIndex = -1;
            public int StartMs;
            public int FadeInMs;
            public bool PreserveAutoQueue;
        }
        private PendingDeckTransition _pendingTransition;
        private DateTime _pendingTransitionReadyUtc = DateTime.MinValue;
        private int _cachedCustomVoiceCount = -1;
        private int _cachedFolderTrackCount = -1;
        private readonly Dictionary<string, float> _auxLoudnessGainCache = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        private string _lastSpecialFilePath = string.Empty;
        private readonly Random _autoRng = new Random();
        private bool _autoSuppressManualCancel;
        private int _lastAutoStatusSecond = -1;
        private enum HotkeyCaptureKind
        {
            None,
            Slot,
            PlayPause,
            HardStop,
            ModeMicOnly,
            ModeMicMusic,
            ModeMusicOnly,
            ModeMasterMute
        }

        private HotkeyCaptureKind _captureKind = HotkeyCaptureKind.None;
        private int _capturingHotkeySlot = -1; // -1 = not capturing
        private long _lastCaptureTickMs;

        private List<DeviceItem> _micDevices = new List<DeviceItem>();
        private List<DeviceItem> _renderDevices = new List<DeviceItem>();
        private List<DeviceItem> _monitorDevices = new List<DeviceItem>();
        private List<ProcessItem> _processes = new List<ProcessItem>();
        private readonly List<PadUiRefs> _padUis = new List<PadUiRefs>();

        public MainWindow()
        {
            InitializeComponent();
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            _settings = AppSettings.Load();

            try
            {
                int hr;
                bool plb = AudioEngineNative.MMM_ProbeProcessLoopback(out hr) != 0;
                if (!plb)
                {
                    RbSrcInclude.IsEnabled = false;
                    RbSrcExclude.IsEnabled = false;
                    _settings.MusicSourceMode = (int)MusicSourceMode.DeviceLoopback;
                }
            }
            catch (Exception ex)
            {
                DarkDialog.Info(this, "LiveDeck 错误", "无法加载音频引擎 AudioEngine.dll：\n" + ex.Message, "退出", isWarning: true);
                _allowExit = true;
                Close();
                return;
            }

            // Apply saved UI settings
            SldMicGain.Value = Math.Max(0, Math.Min(2.0, _settings.MicGain));
            SldMusicGain.Value = Math.Max(0, Math.Min(1.0, _settings.MusicGain));
            SldMasterGain.Value = Math.Max(0, Math.Min(1.5, _settings.MasterGain));
            SldMonitorGain.Value = Math.Max(0, Math.Min(1.0, _settings.MonitorGain));
            ChkMonitorMic.IsChecked = _settings.MonitorMicEnabled;
            ChkMonitorFollowDuck.IsChecked = _settings.MonitorFollowDuck;
            ChkDucking.IsChecked = _settings.DuckingEnabled;
            SldDuckAmount.Value = Math.Max(0, Math.Min(1.0, _settings.DuckingAmount));
            SldDuckHold.Value = Math.Max(0.3, Math.Min(3.0, _settings.DuckingHoldSeconds));
            SldDuckRelease.Value = Math.Max(0.5, Math.Min(4.0, _settings.DuckingReleaseSeconds));
            ChkSyncExternalVol.IsChecked = _settings.SyncExternalAppMonitorVolume;
            ChkNoiseGate.IsChecked = _settings.NoiseGateEnabled;
            SldNoiseGateStrength.Value = Math.Max(0.0, Math.Min(1.0, _settings.NoiseGateStrength));
            UpdateNoiseGateUi();
            SldMicFxIntensity.Value = Math.Max(0, Math.Min(1.0, _settings.MicFxIntensity));
            SetMicFxRadio(_settings.MicFxPreset);
            UpdateMicFxIntensityUi();
            ChkEqEnabled.IsChecked = _settings.EqEnabled;
            ChkHotkeys.IsChecked = _settings.HotkeysEnabled;
            ChkMinimizeToTray.IsChecked = _settings.MinimizeToTray;
            ChkAutoSwitchMic.IsChecked = _settings.AutoSwitchDefaultMic;
            _preQueueDeckPlayMode = (_settings.DeckPlayMode >= 0 && _settings.DeckPlayMode <= 2) ? _settings.DeckPlayMode : 1;
            SetDeckPlayModeRadio(_preQueueDeckPlayMode);
            ChkLoudnessNorm.IsChecked = _settings.LoudnessNormEnabled;
            ChkCrossfade.IsChecked = _settings.CrossfadeEnabled;
            SldCrossfadeSec.Value = Math.Max(1.0, Math.Min(4.0, _settings.CrossfadeSeconds));
            SldCrossfadeSec.IsEnabled = _settings.CrossfadeEnabled;
            SldCrossfadeSec.Opacity = _settings.CrossfadeEnabled ? 1.0 : 0.45;
            TxtCrossfadeSec.Text = string.Format("{0:0.0}秒", SldCrossfadeSec.Value);
            ChkLimiter.IsChecked = _settings.LimiterEnabled;
            SldLimiterThresh.Value = Math.Max(-12.0, Math.Min(-0.1, _settings.LimiterThresholdDb));
            SldLimiterThresh.IsEnabled = _settings.LimiterEnabled;
            SldLimiterThresh.Opacity = _settings.LimiterEnabled ? 1.0 : 0.45;
            TxtLimiterThresh.Text = string.Format("{0:0} dB", Math.Round(SldLimiterThresh.Value));
            if (MiAutoRecordOnStart != null) MiAutoRecordOnStart.IsChecked = _settings.AutoRecordOnStart;
            ChkExternalLoopback.IsChecked = _settings.ExternalLoopbackEnabled;
            PanelExternalLoopback.Visibility = _settings.ExternalLoopbackEnabled ? Visibility.Visible : Visibility.Collapsed;

            SetMixModeRadio((MixMode)_settings.MixMode);
            SetSourceModeRadio((MusicSourceMode)_settings.MusicSourceMode);
            ChkSyncExternalVol.Visibility = (RbSrcInclude.IsChecked == true) ? Visibility.Visible : Visibility.Collapsed;

            try { AudioEngineNative.HideUnusedVbCable16ch(); } catch { }
            RefreshDevices();
            RefreshProcesses();
            EnsureSlotDurationsProbed();
            foreach (var sl in _settings.SongSlots) _settings.RecallTrackMeta(sl);
            bool needSave = TrimTrailingEmptySlots();
            if (_settings.SeedCueMemoriesFromCurrentSlots())
            {
                needSave = true;
            }
            if (needSave)
            {
                SaveSettings();
            }
            RebuildSongPads();
            InitTransportWaveformEvents();
            LoadAllWaveformsAsync();
            AnalyzeAllLoudnessAsync();
            UpdateMixParamLabels();
            UpdateSignalFlowDisplay();
            UpdateStopHotkeyLabel();
            UpdateModeHotkeyBadges();
            PushMixParamsToEngine();
            AudioEngineNative.MMM_SetMasterGain((float)SldMasterGain.Value);
            AudioEngineNative.MMM_SetMasterMute(_isMasterMuted ? 1 : 0);
            PushDspOptionsToEngine();
            AudioEngineNative.MMM_SetLimiterParams(_settings.LimiterEnabled ? 1 : 0, (float)_settings.LimiterThresholdDb);
            PushMicFxToEngine();
            PushEqParamsToEngine();
            PushMonitorParamsToEngine();
            AudioEngineNative.MMM_SetMonitorFollowDuck(_settings.MonitorFollowDuck ? 1 : 0);
            AudioEngineNative.MMM_DeckSetLoop(_preQueueDeckPlayMode == 1 ? 1 : 0);
            UpdatePlayQueueVisuals();

            SnapshotOriginalPhysicalMic();

            _hotkeys = new GlobalHotkeyManager();
            _hotkeys.Attach(this);
            _hotkeys.HotkeyPressed += OnHotkeyPressed;
            _hotkeys.RawInputCaptured += OnRawInputCaptured;
            RegisterHotkeysIfEnabled();

            InitTrayIcon();
            try
            {
                string pipsCache = TimeSignalGenerator.EnsureFixedSixPipsPath();
                _ = System.Threading.Tasks.Task.Run(() =>
                {
                    try { TimeSignalGenerator.EnsureAllDefaultHourVoicesExtracted(); } catch { }
                    GetAuxTrackLoudnessGain(pipsCache, forceAnalyze: true);
                });
            }
            catch { }
            RefreshBroadcastBankCache();
            UpdateBroadcastClock();
            RefreshBroadcastAutoBarUi();
            UpdateAudioRoutingSummary();

            _meterTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
            _meterTimer.Tick += MeterTimer_Tick;
            _meterTimer.Start();

            _isInitializing = false;
            SyncExternalLoopbackHostMode(autoOpenGlass: false);
            RebuildSfxBar();
            UpdateVersionBadgeVisual();
            if (_settings != null && _settings.AutoCheckUpdates)
            {
                _ = CheckForUpdateSilentOnStartupAsync();
            }

            bool hasVirtualCable = _renderDevices.Any(d => d.IsVirtualCable);
            if (!hasVirtualCable)
            {
                bool install = DarkDialog.Confirm(
                    this,
                    "LiveDeck 初始化",
                    "检测到尚未安装 VB-Cable 虚拟声卡驱动。\n\n说明：VB-Cable 属于 VB-Audio 闭源软件（官网：https://vb-audio.com/Cable/），本软件附带其驱动包以便本地一键安装。是否现在自动安装？\n（安装过程中会自动保护您原有的默认耳机和麦克风）",
                    "自动安装", "暂不安装", isDanger: false);
                if (install)
                {
                    await InstallVbCableEmbeddedAsync();
                }
                return;
            }

            // Auto-start mixing & take over default mic when VB-Cable is ready
            var selMic = CmbMicDevice.SelectedItem as DeviceItem;
            var selOut = CmbOutputDevice.SelectedItem as DeviceItem;
            if (ChkAutoSwitchMic.IsChecked == true &&
                selMic != null && !selMic.IsVirtualCable &&
                selOut != null && selOut.IsVirtualCable &&
                FindCableOutputDevice() != null)
            {
                StartMixingCore(silent: true);
            }

            UpdateResponsiveScaleAndLayout();
        }

        private void InitTrayIcon()
        {
            Icon icon = null;
            try
            {
                var info = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/app.ico", UriKind.Absolute));
                if (info != null && info.Stream != null)
                {
                    using (var s = info.Stream) icon = new Icon(s);
                }
            }
            catch { }

            _trayIcon = new NotifyIcon
            {
                Icon = icon ?? SystemIcons.Application,
                Text = "LiveDeck 主播调音台 · 外界文化传媒制作",
                Visible = true
            };

            var menu = new ContextMenuStrip();
            menu.Items.Add(new ToolStripMenuItem("停止当前歌曲", null, (s, e) => Dispatcher.Invoke(StopDeckPlayback)));
            menu.Items.Add(new ToolStripMenuItem("仅麦克风", null, (s, e) => Dispatcher.Invoke(() => SetMixMode(MixMode.MicOnly))));
            menu.Items.Add(new ToolStripMenuItem("麦克风 + 音乐", null, (s, e) => Dispatcher.Invoke(() => SetMixMode(MixMode.MicAndMusic))));
            menu.Items.Add(new ToolStripMenuItem("仅音乐", null, (s, e) => Dispatcher.Invoke(() => SetMixMode(MixMode.MusicOnly))));
            menu.Items.Add(new ToolStripMenuItem("紧急静音 / 恢复", null, (s, e) => Dispatcher.Invoke(ToggleMasterMute)));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem("打开主界面", null, (s, e) => Dispatcher.Invoke(RestoreAndBringToFront)));
            menu.Items.Add(new ToolStripMenuItem("退出 LiveDeck（自动恢复原麦）", null, (s, e) => Dispatcher.Invoke(ExitApplication)));

            _trayIcon.ContextMenuStrip = menu;
            _trayIcon.DoubleClick += (s, e) => Dispatcher.Invoke(RestoreAndBringToFront);
        }

        public void RestoreAndBringToFront()
        {
            Show();
            if (WindowState == WindowState.Minimized)
            {
                WindowState = _lastNonMinimizedState;
            }
            bool prev = Topmost;
            Topmost = true;
            Topmost = prev;
            Activate();
            Focus();
        }

        private void ExitApplication()
        {
            _allowExit = true;
            Close();
        }

        private void BtnMinimize_Click(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState.Minimized;
        }

        private void BtnMaximize_Click(object sender, RoutedEventArgs e)
        {
            WindowState = (WindowState == WindowState.Maximized) ? WindowState.Normal : WindowState.Maximized;
        }

        private void Window_StateChanged(object sender, EventArgs e)
        {
            if (WindowState != WindowState.Minimized)
            {
                _lastNonMinimizedState = WindowState;
            }
            if (RootFrameBorder != null && BtnMaximize != null)
            {
                RootFrameBorder.Padding = new Thickness(0);
                if (WindowState == WindowState.Maximized)
                {
                    RootFrameBorder.BorderThickness = new Thickness(0);
                    if (IconMaximize != null) IconMaximize.Data = Geometry.Parse("M 0.5,2.5 H 7.5 V 9.5 H 0.5 Z M 2.5,2.5 V 0.5 H 9.5 V 7.5 H 7.5");
                    BtnMaximize.ToolTip = "还原默认窗口大小";
                }
                else
                {
                    RootFrameBorder.BorderThickness = new Thickness(1);
                    if (IconMaximize != null) IconMaximize.Data = Geometry.Parse("M 0.5,0.5 H 9.5 V 9.5 H 0.5 Z");
                    BtnMaximize.ToolTip = "最大化（全屏铺满工作区）";
                }
            }
            UpdateResponsiveScaleAndLayout();
        }

        private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            UpdateResponsiveScaleAndLayout();
        }

        private void UpdateResponsiveScaleAndLayout()
        {
            if (RootFrameBorder == null || ScaledRootGrid == null || UiScaleTransform == null || ColLeftMixer == null) return;
            if (WindowState == WindowState.Minimized || ActualWidth <= 100 || ActualHeight <= 100) return;

            double padX = RootFrameBorder.Padding.Left + RootFrameBorder.Padding.Right +
                          RootFrameBorder.BorderThickness.Left + RootFrameBorder.BorderThickness.Right;
            double padY = RootFrameBorder.Padding.Top + RootFrameBorder.Padding.Bottom +
                          RootFrameBorder.BorderThickness.Top + RootFrameBorder.BorderThickness.Bottom;
            double availW = Math.Max(100.0, ActualWidth - padX);
            double availH = Math.Max(100.0, ActualHeight - padY);

            // Quantized studio zoom stops prevent fractional sub-pixel ClearType blur while resizing.
            // Normal/medium dragged windows stay at razor-sharp 1:1 native pixels while expanding song deck.
            double targetScale = 1.0;
            if (availW >= 1980.0 && availH >= 1320.0)
            {
                targetScale = 1.5;
            }
            else if (availW >= 1660.0 && availH >= 1100.0)
            {
                targetScale = 1.25;
            }

            if (Math.Abs(targetScale - _currentUiScale) >= 0.005)
            {
                _currentUiScale = targetScale;
                UiScaleTransform.ScaleX = targetScale;
                UiScaleTransform.ScaleY = targetScale;
                TextOptions.SetTextFormattingMode(ScaledRootGrid, targetScale > 1.02 ? TextFormattingMode.Ideal : TextFormattingMode.Display);
                TextOptions.SetTextRenderingMode(ScaledRootGrid, TextRenderingMode.ClearType);
                RenderOptions.SetClearTypeHint(ScaledRootGrid, ClearTypeHint.Enabled);
                var chrome = System.Windows.Shell.WindowChrome.GetWindowChrome(this);
                if (chrome != null)
                {
                    chrome.CaptionHeight = Math.Round(56.0 * targetScale);
                }
                Dispatcher.BeginInvoke(new Action(() => UpdateSongPadsViewportSnap()), DispatcherPriority.Loaded);
            }

            double logicalW = availW / _currentUiScale;
            double extraW = Math.Max(0.0, logicalW - BaseWindowWidth);
            double targetLeftW = Math.Round(BaseLeftColWidth + Math.Min(MaxLeftColWidth - BaseLeftColWidth, extraW * 0.35));
            double widthThreshold = _isInSizeMoveLoop ? 4.0 : 1.0;
            if (Math.Abs(ColLeftMixer.Width.Value - targetLeftW) >= widthThreshold)
            {
                ColLeftMixer.Width = new GridLength(targetLeftW);
                if (ColTitlebarLeft != null) ColTitlebarLeft.Width = new GridLength(targetLeftW);
            }

            UpdateAudioRoutingDockMode(availH / _currentUiScale);
            SyncAudioRoutingPopupBounds();
        }

        private void SyncAudioRoutingPopupBounds()
        {
            if (PopupAudioRoutingCardWrap == null) return;
            double leftColW = (ColLeftMixer != null && ColLeftMixer.ActualWidth > 100) ? ColLeftMixer.ActualWidth : 612.0;
            double cardW = Math.Max(480.0, leftColW - 16.0);
            PopupAudioRoutingCardWrap.Width = cardW;
            if (PopupAudioRoutingScale != null)
            {
                PopupAudioRoutingScale.ScaleX = _currentUiScale;
                PopupAudioRoutingScale.ScaleY = _currentUiScale;
            }
            if (PopupAudioRouting != null)
            {
                PopupAudioRouting.HorizontalOffset = -17.0 * _currentUiScale;
                PopupAudioRouting.VerticalOffset = 6.0 * _currentUiScale;
            }
        }

        private void UpdateAudioRoutingDockMode(double logicalH)
        {
            if (InlineAudioRoutingHost == null || PopupAudioRoutingBodyHost == null || PanelAudioRoutingBody == null) return;
            // Audio Routing stays inline whenever logicalH >= 1025 (with 25px hysteresis); NEVER collapse when toggling external loopback!
            bool wantInline = _isAudioRoutingInline ? (logicalH >= 1000.0) : (logicalH >= 1025.0);
            bool dockChanged = (wantInline != _isAudioRoutingInline);

            if (dockChanged)
            {
                _isAudioRoutingInline = wantInline;
                if (wantInline)
                {
                    if (PopupAudioRouting != null && PopupAudioRouting.IsOpen)
                        PopupAudioRouting.IsOpen = false;
                    PopupAudioRoutingBodyHost.Child = null;
                    InlineAudioRoutingHost.Child = PanelAudioRoutingBody;
                    InlineAudioRoutingHost.Visibility = Visibility.Visible;
                    if (BtnToggleAudioRouting != null)
                    {
                        BtnToggleAudioRouting.Visibility = Visibility.Collapsed;
                        BtnToggleAudioRouting.IsChecked = false;
                        BtnToggleAudioRouting.IsHitTestVisible = true;
                    }
                    if (InlineRoutingHeader != null) InlineRoutingHeader.Visibility = Visibility.Visible;
                }
                else
                {
                    CloseExtLoopbackGlassOverlay();
                    InlineAudioRoutingHost.Child = null;
                    InlineAudioRoutingHost.Visibility = Visibility.Collapsed;
                    PopupAudioRoutingBodyHost.Child = PanelAudioRoutingBody;
                    if (InlineRoutingHeader != null) InlineRoutingHeader.Visibility = Visibility.Collapsed;
                    if (BtnToggleAudioRouting != null)
                    {
                        BtnToggleAudioRouting.Visibility = Visibility.Visible;
                        BtnToggleAudioRouting.IsChecked = false;
                        BtnToggleAudioRouting.IsHitTestVisible = true;
                    }
                }
            }

            // In tall inline mode, use frosted-glass popover for external loopback until height >= 1130px (with 25px hysteresis)
            bool wantGlassMode = false;
            if (_isAudioRoutingInline)
            {
                bool wantFullInline = _isExtLoopbackGlassMode ? (logicalH >= 1130.0) : (logicalH >= 1105.0);
                wantGlassMode = !wantFullInline;
            }
            bool glassModeChanged = (wantGlassMode != _isExtLoopbackGlassMode);
            _isExtLoopbackGlassMode = wantGlassMode;

            if (dockChanged || glassModeChanged)
            {
                SyncExternalLoopbackHostMode(autoOpenGlass: false);
            }
            else if (ExtLoopbackGlassOverlay != null && ExtLoopbackGlassOverlay.Visibility == Visibility.Visible)
            {
                PositionExtLoopbackGlassCard();
            }
        }

        private void UpdateExternalLoopbackSummaryText()
        {
            if (TxtExtLoopbackGlassSummary == null) return;
            var mode = GetSelectedSourceMode();
            string label = "选择软件";
            string tip = "点击展开/收起外部软件内录设置";
            if (mode == MusicSourceMode.DeviceLoopback)
            {
                var dev = CmbLoopbackDevice != null ? (CmbLoopbackDevice.SelectedItem as DeviceItem) : null;
                string devShort = dev != null ? (!string.IsNullOrWhiteSpace(dev.ShortName) ? dev.ShortName : dev.Name) : string.Empty;
                label = !string.IsNullOrWhiteSpace(devShort) ? ("设备：" + devShort) : "整个设备";
                if (dev != null && !string.IsNullOrWhiteSpace(dev.DisplayText))
                    tip = "当前内录：" + dev.DisplayText + "\n点击展开/收起外部软件内录设置";
            }
            else
            {
                var proc = CmbProcessSource != null ? (CmbProcessSource.SelectedItem as ProcessItem) : null;
                if (proc != null)
                {
                    string cleanName = !string.IsNullOrWhiteSpace(proc.FriendlyName)
                        ? proc.FriendlyName
                        : (!string.IsNullOrWhiteSpace(proc.ProcessName) ? proc.ProcessName : proc.DisplayText);
                    if (!string.IsNullOrWhiteSpace(cleanName))
                    {
                        label = (mode == MusicSourceMode.ProcessExclude ? "排除：" : string.Empty) + cleanName;
                    }
                    if (!string.IsNullOrWhiteSpace(proc.DisplayText))
                        tip = "当前内录：" + proc.DisplayText + "\n点击展开/收起外部软件内录设置";
                }
            }
            TxtExtLoopbackGlassSummary.Text = label;
            if (BtnExtLoopbackGlassTrigger != null) BtnExtLoopbackGlassTrigger.ToolTip = tip;
        }

        private static readonly SolidColorBrush BrushExtPflDarkAmberBg = FreezeBrush(System.Windows.Media.Color.FromRgb(0x78, 0x35, 0x0F));
        private static readonly SolidColorBrush BrushExtPflDarkAmberBorder = FreezeBrush(System.Windows.Media.Color.FromRgb(0xF5, 0x9E, 0x0B));
        private static readonly SolidColorBrush BrushExtPflDarkAmberFg = FreezeBrush(System.Windows.Media.Color.FromRgb(0xFE, 0xF3, 0xC7));
        private static readonly SolidColorBrush BrushExtPflLightAmberBg = FreezeBrush(System.Windows.Media.Color.FromRgb(0xFE, 0xF3, 0xC7));
        private static readonly SolidColorBrush BrushExtPflLightAmberBorder = FreezeBrush(System.Windows.Media.Color.FromRgb(0xD9, 0x77, 0x06));
        private static readonly SolidColorBrush BrushExtPflLightAmberFg = FreezeBrush(System.Windows.Media.Color.FromRgb(0x92, 0x40, 0x0E));
        private static readonly SolidColorBrush BrushExtPflDarkGreenBg = FreezeBrush(System.Windows.Media.Color.FromRgb(0x14, 0x53, 0x2D));
        private static readonly SolidColorBrush BrushExtPflDarkGreenBorder = FreezeBrush(System.Windows.Media.Color.FromRgb(0x22, 0xC5, 0x5E));
        private static readonly SolidColorBrush BrushExtPflDarkGreenFg = FreezeBrush(System.Windows.Media.Color.FromRgb(0xDC, 0xFC, 0xE7));
        private static readonly SolidColorBrush BrushExtPflDarkGreenDot = FreezeBrush(System.Windows.Media.Color.FromRgb(0x4A, 0xDE, 0x80));
        private static readonly SolidColorBrush BrushExtPflLightGreenBg = FreezeBrush(System.Windows.Media.Color.FromRgb(0xDC, 0xFC, 0xE7));
        private static readonly SolidColorBrush BrushExtPflLightGreenBorder = FreezeBrush(System.Windows.Media.Color.FromRgb(0x16, 0xA3, 0x4A));
        private static readonly SolidColorBrush BrushExtPflLightGreenFg = FreezeBrush(System.Windows.Media.Color.FromRgb(0x14, 0x53, 0x2D));
        private static readonly SolidColorBrush BrushRoutingDarkLabel = FreezeBrush(System.Windows.Media.Color.FromRgb(0xB6, 0xC6, 0xDC));
        private static readonly SolidColorBrush BrushRoutingLightLabel = FreezeBrush(System.Windows.Media.Color.FromRgb(0x64, 0x74, 0x8B));
        private static readonly SolidColorBrush BrushRoutingDarkDivider = FreezeBrush(System.Windows.Media.Color.FromRgb(0x2A, 0x3F, 0x63));
        private static readonly SolidColorBrush BrushRoutingLightDivider = FreezeBrush(System.Windows.Media.Color.FromRgb(0xE2, 0xE8, 0xF0));
        private static readonly SolidColorBrush BrushExtSegDarkBg = FreezeBrush(System.Windows.Media.Color.FromRgb(0x0C, 0x15, 0x26));
        private static readonly SolidColorBrush BrushExtSegLightBorder = FreezeBrush(System.Windows.Media.Color.FromRgb(0xCB, 0xD5, 0xE1));

        private void UpdateExtLoopbackPflVisual()
        {
            if (BtnExtLoopbackPfl == null) return;
            bool extOn = ChkExternalLoopback != null && ChkExternalLoopback.IsChecked == true;
            BtnExtLoopbackPfl.Visibility = extOn ? Visibility.Visible : Visibility.Collapsed;
            BtnExtLoopbackPfl.IsChecked = _isExtLoopbackPflOnly;
            bool isDark = (_audioRoutingBodyIsDark == true);

            if (_isExtLoopbackPflOnly)
            {
                if (isDark)
                {
                    BtnExtLoopbackPfl.Background = BrushExtPflDarkAmberBg;
                    BtnExtLoopbackPfl.BorderBrush = BrushExtPflDarkAmberBorder;
                    BtnExtLoopbackPfl.Foreground = BrushExtPflDarkAmberFg;
                }
                else
                {
                    BtnExtLoopbackPfl.Background = BrushExtPflLightAmberBg;
                    BtnExtLoopbackPfl.BorderBrush = BrushExtPflLightAmberBorder;
                    BtnExtLoopbackPfl.Foreground = BrushExtPflLightAmberFg;
                }
                if (ExtPflOnAirDot != null) ExtPflOnAirDot.Visibility = Visibility.Collapsed;
                if (ExtPflHeadphoneIcon != null) ExtPflHeadphoneIcon.Visibility = Visibility.Visible;
                if (TxtExtLoopbackPfl != null) TxtExtLoopbackPfl.Text = "仅自听";
            }
            else
            {
                if (isDark)
                {
                    BtnExtLoopbackPfl.Background = BrushExtPflDarkGreenBg;
                    BtnExtLoopbackPfl.BorderBrush = BrushExtPflDarkGreenBorder;
                    BtnExtLoopbackPfl.Foreground = BrushExtPflDarkGreenFg;
                    if (ExtPflOnAirDot != null) ExtPflOnAirDot.Fill = BrushExtPflDarkGreenDot;
                }
                else
                {
                    BtnExtLoopbackPfl.Background = BrushExtPflLightGreenBg;
                    BtnExtLoopbackPfl.BorderBrush = BrushExtPflLightGreenBorder;
                    BtnExtLoopbackPfl.Foreground = BrushExtPflLightGreenFg;
                    if (ExtPflOnAirDot != null) ExtPflOnAirDot.Fill = BrushExtPflLightGreenBorder;
                }
                if (ExtPflOnAirDot != null) ExtPflOnAirDot.Visibility = Visibility.Visible;
                if (ExtPflHeadphoneIcon != null) ExtPflHeadphoneIcon.Visibility = Visibility.Collapsed;
                if (TxtExtLoopbackPfl != null) TxtExtLoopbackPfl.Text = "推给观众";
            }
        }

        private void BtnExtLoopbackPfl_Click(object sender, RoutedEventArgs e)
        {
            _isExtLoopbackPflOnly = !_isExtLoopbackPflOnly;
            AudioEngineNative.MMM_SetLoopbackToAir(_isExtLoopbackPflOnly ? 0 : 1);
            SyncExternalAppVolumeToMonitor();
            UpdateExtLoopbackPflVisual();
            UpdateSignalFlowDisplay();
            if (TxtFooterStatus != null)
            {
                TxtFooterStatus.Text = _isExtLoopbackPflOnly
                    ? "外部内录已切为「仅自听」：仅自己耳机试听，不送给观众（内置歌单与人声不受影响）"
                    : "外部内录已恢复「推给观众」：当前软件声音已同步混入直播总线";
            }
        }

        private void ApplyAudioRoutingBodyTheme(bool isDark)
        {
            if (_audioRoutingBodyIsDark == isDark) return;
            _audioRoutingBodyIsDark = isDark;

            if (isDark)
            {
                if (RoutingTopDividerBorder != null)
                {
                    RoutingTopDividerBorder.BorderThickness = new Thickness(0);
                    RoutingTopDividerBorder.Padding = new Thickness(0);
                }
                if (LblRoutingMic != null) LblRoutingMic.Foreground = BrushRoutingDarkLabel;
                if (LblRoutingOutput != null) LblRoutingOutput.Foreground = BrushRoutingDarkLabel;
                if (LblRoutingMonitor != null) LblRoutingMonitor.Foreground = BrushRoutingDarkLabel;
                var cmbStyle = TryFindResource("DarkOledComboBox") as Style;
                if (cmbStyle != null)
                {
                    if (CmbMicDevice != null) CmbMicDevice.Style = cmbStyle;
                    if (CmbOutputDevice != null) CmbOutputDevice.Style = cmbStyle;
                    if (CmbMonitorDevice != null) CmbMonitorDevice.Style = cmbStyle;
                }
                var chkStyle = TryFindResource("DarkOledToggleSwitch") as Style;
                if (chkStyle != null)
                {
                    if (ChkMonitorMic != null) ChkMonitorMic.Style = chkStyle;
                    if (ChkExternalLoopback != null) ChkExternalLoopback.Style = chkStyle;
                }
                if (RoutingBottomDividerBorder != null)
                    RoutingBottomDividerBorder.BorderBrush = BrushRoutingDarkDivider;
            }
            else
            {
                if (RoutingTopDividerBorder != null)
                {
                    RoutingTopDividerBorder.BorderBrush = BrushRoutingLightDivider;
                    RoutingTopDividerBorder.BorderThickness = new Thickness(0, 1, 0, 0);
                    RoutingTopDividerBorder.Padding = new Thickness(0, 8, 0, 0);
                }
                if (LblRoutingMic != null) LblRoutingMic.Foreground = BrushRoutingLightLabel;
                if (LblRoutingOutput != null) LblRoutingOutput.Foreground = BrushRoutingLightLabel;
                if (LblRoutingMonitor != null) LblRoutingMonitor.Foreground = BrushRoutingLightLabel;
                if (CmbMicDevice != null) CmbMicDevice.ClearValue(FrameworkElement.StyleProperty);
                if (CmbOutputDevice != null) CmbOutputDevice.ClearValue(FrameworkElement.StyleProperty);
                if (CmbMonitorDevice != null) CmbMonitorDevice.ClearValue(FrameworkElement.StyleProperty);
                var chkStyle = TryFindResource("ToggleSwitch") as Style;
                if (chkStyle != null)
                {
                    if (ChkMonitorMic != null) ChkMonitorMic.Style = chkStyle;
                    if (ChkExternalLoopback != null) ChkExternalLoopback.Style = chkStyle;
                }
                if (RoutingBottomDividerBorder != null)
                    RoutingBottomDividerBorder.BorderBrush = BrushRoutingLightDivider;
            }
            UpdateExtLoopbackPflVisual();
        }

        private void ApplyExternalLoopbackPanelTheme(bool isDarkOled)
        {
            if (_extLoopbackPanelIsDark == isDarkOled) return;
            _extLoopbackPanelIsDark = isDarkOled;

            if (isDarkOled)
            {
                if (ExternalLoopbackSegTrackBorder != null)
                {
                    ExternalLoopbackSegTrackBorder.Background = BrushExtSegDarkBg;
                    ExternalLoopbackSegTrackBorder.BorderBrush = BrushRoutingDarkDivider;
                }
                var segStyle = TryFindResource("DarkOledSegmentRadio") as Style;
                if (segStyle != null)
                {
                    if (RbSrcInclude != null) RbSrcInclude.Style = segStyle;
                    if (RbSrcExclude != null) RbSrcExclude.Style = segStyle;
                    if (RbSrcDevice != null) RbSrcDevice.Style = segStyle;
                }
                var cmbStyle = TryFindResource("DarkOledComboBox") as Style;
                if (cmbStyle != null)
                {
                    if (CmbProcessSource != null) CmbProcessSource.Style = cmbStyle;
                    if (CmbLoopbackDevice != null) CmbLoopbackDevice.Style = cmbStyle;
                }
                var btnStyle = TryFindResource("DarkOledButton") as Style;
                if (btnStyle != null && BtnRefreshProcs != null) BtnRefreshProcs.Style = btnStyle;
                var chkStyle = TryFindResource("DarkOledToggleSwitch") as Style;
                if (chkStyle != null && ChkSyncExternalVol != null) ChkSyncExternalVol.Style = chkStyle;
            }
            else
            {
                if (ExternalLoopbackSegTrackBorder != null)
                {
                    ExternalLoopbackSegTrackBorder.Background = BrushRoutingLightDivider;
                    ExternalLoopbackSegTrackBorder.BorderBrush = BrushExtSegLightBorder;
                }
                var segStyle = TryFindResource("SegmentRadio") as Style;
                if (segStyle != null)
                {
                    if (RbSrcInclude != null) RbSrcInclude.Style = segStyle;
                    if (RbSrcExclude != null) RbSrcExclude.Style = segStyle;
                    if (RbSrcDevice != null) RbSrcDevice.Style = segStyle;
                }
                if (CmbProcessSource != null) CmbProcessSource.ClearValue(FrameworkElement.StyleProperty);
                if (CmbLoopbackDevice != null) CmbLoopbackDevice.ClearValue(FrameworkElement.StyleProperty);
                var btnStyle = TryFindResource("TactileGrayButton") as Style;
                if (btnStyle != null && BtnRefreshProcs != null) BtnRefreshProcs.Style = btnStyle;
                var chkStyle = TryFindResource("ToggleSwitch") as Style;
                if (chkStyle != null && ChkSyncExternalVol != null) ChkSyncExternalVol.Style = chkStyle;
            }
        }

        private void SyncExternalLoopbackHostMode(bool autoOpenGlass)
        {
            if (PanelExternalLoopback == null || ExternalLoopbackInlineHost == null || ExtLoopbackGlassContentHost == null) return;
            bool extOn = ChkExternalLoopback != null && ChkExternalLoopback.IsChecked == true;
            UpdateExternalLoopbackSummaryText();

            bool isRoutingBodyDark = !_isAudioRoutingInline;
            bool isExtLoopbackDark = !_isAudioRoutingInline || _isExtLoopbackGlassMode;
            ApplyAudioRoutingBodyTheme(isRoutingBodyDark);
            ApplyExternalLoopbackPanelTheme(isExtLoopbackDark);
            UpdateExtLoopbackPflVisual();

            if (_isAudioRoutingInline && _isExtLoopbackGlassMode)
            {
                if (BtnExtLoopbackGlassTrigger != null)
                    BtnExtLoopbackGlassTrigger.Visibility = extOn ? Visibility.Visible : Visibility.Collapsed;

                if (!ReferenceEquals(ExtLoopbackGlassContentHost.Child, PanelExternalLoopback))
                {
                    ExternalLoopbackInlineHost.Child = null;
                    PanelExternalLoopback.Margin = new Thickness(0, 2, 0, 0);
                    ExtLoopbackGlassContentHost.Child = PanelExternalLoopback;
                }
                PanelExternalLoopback.Visibility = Visibility.Visible;

                if (extOn && autoOpenGlass)
                {
                    OpenExtLoopbackGlassOverlay();
                }
                else if (!extOn)
                {
                    CloseExtLoopbackGlassOverlay();
                }
            }
            else
            {
                CloseExtLoopbackGlassOverlay();
                if (BtnExtLoopbackGlassTrigger != null)
                    BtnExtLoopbackGlassTrigger.Visibility = Visibility.Collapsed;

                if (!ReferenceEquals(ExternalLoopbackInlineHost.Child, PanelExternalLoopback))
                {
                    ExtLoopbackGlassContentHost.Child = null;
                    PanelExternalLoopback.Margin = new Thickness(0, 7, 0, 0);
                    ExternalLoopbackInlineHost.Child = PanelExternalLoopback;
                }
                PanelExternalLoopback.Visibility = extOn ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private void OpenExtLoopbackGlassOverlay()
        {
            if (ExtLoopbackGlassOverlay == null || ExtLoopbackGlassCard == null) return;
            if (PlayQueuePopup != null && PlayQueuePopup.IsOpen) PlayQueuePopup.IsOpen = false;
            if (PopupPlayHistory != null && PopupPlayHistory.IsOpen) PopupPlayHistory.IsOpen = false;
            if (PanelExternalLoopback != null) PanelExternalLoopback.Visibility = Visibility.Visible;
            ExtLoopbackGlassOverlay.Visibility = Visibility.Visible;
            PositionExtLoopbackGlassCard();
            Dispatcher.BeginInvoke(new Action(PositionExtLoopbackGlassCard), DispatcherPriority.Loaded);
        }

        private void CloseExtLoopbackGlassOverlay()
        {
            if (ExtLoopbackGlassOverlay != null && ExtLoopbackGlassOverlay.Visibility != Visibility.Collapsed)
            {
                ExtLoopbackGlassOverlay.Visibility = Visibility.Collapsed;
            }
        }

        private void BtnCloseAudioRoutingPopup_Click(object sender, RoutedEventArgs e)
        {
            if (PopupAudioRouting != null)
                PopupAudioRouting.IsOpen = false;
        }

        private void PositionExtLoopbackGlassCard()
        {
            if (ExtLoopbackGlassOverlay == null || ExtLoopbackGlassOverlay.Visibility != Visibility.Visible) return;
            if (ExtLoopbackGlassCard == null || MainBodyGrid == null || ExternalLoopbackHeaderRow == null) return;
            if (MainBodyGrid.ActualWidth < 100 || MainBodyGrid.ActualHeight < 100) return;

            double leftColW = (ColLeftMixer != null && ColLeftMixer.ActualWidth > 100) ? ColLeftMixer.ActualWidth : 612.0;
            double cardW = Math.Max(480.0, leftColW - 16.0);
            ExtLoopbackGlassCard.Width = cardW;

            System.Windows.Point anchor;
            try
            {
                anchor = ExternalLoopbackHeaderRow.TranslatePoint(
                    new System.Windows.Point(0, ExternalLoopbackHeaderRow.ActualHeight), MainBodyGrid);
            }
            catch
            {
                return;
            }

            double cardH = ExtLoopbackGlassCard.ActualHeight;
            if (cardH < 40.0)
            {
                ExtLoopbackGlassCard.Measure(new System.Windows.Size(cardW, 500.0));
                cardH = ExtLoopbackGlassCard.DesiredSize.Height;
            }
            if (cardH < 40.0) cardH = 148.0;

            // Match full inner width of LeftMixerCard (8px symmetrical margin, cleanly covering right-edge CLIP lights)
            double left = 8.0;
            double top = Math.Max(8.0, anchor.Y + 8.0);
            if (top + cardH > MainBodyGrid.ActualHeight - 8.0)
            {
                top = Math.Max(8.0, MainBodyGrid.ActualHeight - cardH - 8.0);
            }

            ExtLoopbackGlassCard.Margin = new Thickness(left, top, 0, 0);
        }

        private void ExtLoopbackGlassCard_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            PositionExtLoopbackGlassCard();
        }

        private void ExtLoopbackGlassBackdrop_MouseDown(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            CloseExtLoopbackGlassOverlay();
        }

        private void BtnExtLoopbackGlassTrigger_Click(object sender, RoutedEventArgs e)
        {
            if (ExtLoopbackGlassOverlay == null) return;
            if (ExtLoopbackGlassOverlay.Visibility == Visibility.Visible)
                CloseExtLoopbackGlassOverlay();
            else
                OpenExtLoopbackGlassOverlay();
        }

        private void BtnCloseExtLoopbackGlass_Click(object sender, RoutedEventArgs e)
        {
            CloseExtLoopbackGlassOverlay();
        }

        private void UpdateVersionBadgeVisual(bool checking = false)
        {
            if (TxtVersionBadge == null || BtnVersionUpdate == null) return;

            if (_latestUpdateInfo != null && _latestUpdateInfo.HasUpdate)
            {
                BtnVersionUpdate.Background = BrushExtPflLightAmberBg;
                BtnVersionUpdate.BorderBrush = BrushExtPflLightAmberBorder;
                BtnVersionUpdate.Foreground = BrushExtPflLightAmberFg;
                if (VersionBadgeDot != null) VersionBadgeDot.Visibility = Visibility.Collapsed;
                if (IconVersionUpdate != null) IconVersionUpdate.Visibility = Visibility.Visible;
                if (VersionBadgeSep != null)
                {
                    VersionBadgeSep.Fill = BrushExtPflDarkAmberBorder;
                    VersionBadgeSep.Visibility = Visibility.Visible;
                }
                TxtVersionBadge.Text = _latestUpdateInfo.VersionText;
                if (TxtVersionAction != null)
                {
                    TxtVersionAction.Text = "更新";
                    TxtVersionAction.Visibility = Visibility.Visible;
                }
                BtnVersionUpdate.ToolTip = "发现新版本 " + _latestUpdateInfo.VersionText + " · 点击查看更新说明并一键升级";
            }
            else
            {
                BtnVersionUpdate.Background = BrushExtPflLightGreenBg;
                BtnVersionUpdate.BorderBrush = BrushExtPflLightGreenBorder;
                BtnVersionUpdate.Foreground = BrushExtPflLightGreenFg;
                if (VersionBadgeDot != null) VersionBadgeDot.Visibility = Visibility.Visible;
                if (IconVersionUpdate != null) IconVersionUpdate.Visibility = Visibility.Collapsed;
                if (VersionBadgeSep != null) VersionBadgeSep.Visibility = Visibility.Collapsed;
                if (TxtVersionAction != null) TxtVersionAction.Visibility = Visibility.Collapsed;
                string cur = UpdateService.GetCurrentVersionDisplay();
                TxtVersionBadge.Text = cur;
                BtnVersionUpdate.ToolTip = "当前版本：LiveDeck " + cur + " · 点击检查在线更新";
            }
        }

        private async System.Threading.Tasks.Task CheckForUpdateSilentOnStartupAsync()
        {
            if (_isCheckingUpdate) return;
            _isCheckingUpdate = true;
            try
            {
                await System.Threading.Tasks.Task.Delay(2500);
                var info = await UpdateService.CheckForUpdateAsync(System.Threading.CancellationToken.None);
                _latestUpdateInfo = info;
                UpdateVersionBadgeVisual();
            }
            catch
            {
                // Silent failure on startup: never interrupt live streaming
            }
            finally
            {
                _isCheckingUpdate = false;
            }
        }

        private void BtnVersionUpdate_Click(object sender, RoutedEventArgs e)
        {
            if (_updateWindow != null)
            {
                if (_updateWindow.IsVisible)
                {
                    _updateWindow.Activate();
                    return;
                }
                _updateWindow = null;
            }

            _updateWindow = new UpdateWindow(
                _latestUpdateInfo,
                _settings != null ? _settings.AutoCheckUpdates : true,
                enabled =>
                {
                    if (_settings != null)
                    {
                        _settings.AutoCheckUpdates = enabled;
                        SaveSettings();
                    }
                },
                () => _isRunning,
                info =>
                {
                    _latestUpdateInfo = info;
                    UpdateVersionBadgeVisual();
                },
                () =>
                {
                    _allowExit = true;
                    Close();
                    Application.Current?.Shutdown(0);
                });
            _updateWindow.Owner = this;
            _updateWindow.Closed += (s, args) => { _updateWindow = null; };
            _updateWindow.Show();
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void Window_Closing(object sender, CancelEventArgs e)
        {
            if (!_allowExit && ChkMinimizeToTray.IsChecked == true)
            {
                e.Cancel = true;
                if (_captureKind != HotkeyCaptureKind.None) EndHotkeyCapture();
                if (_eqWindow != null && _eqWindow.IsVisible) _eqWindow.Hide();
                Hide();
                if (_trayIcon != null)
                {
                    string trayMsg = _isRunning
                        ? "快捷键仍可在后台切歌；右键托盘选“退出”将自动切回原麦克风。"
                        : "调音台当前已停止，全局快捷键已自动释放，不会影响正常打字或游戏。";
                    _trayIcon.ShowBalloonTip(2000, "LiveDeck 已最小化到托盘", trayMsg, ToolTipIcon.Info);
                }
                return;
            }

            if (_meterTimer != null) _meterTimer.Stop();
            if (_toastTimer != null) _toastTimer.Stop();
            if (_padDragAutoScrollTimer != null) _padDragAutoScrollTimer.Stop();
            if (_queueDragAutoScrollTimer != null) _queueDragAutoScrollTimer.Stop();
            if (_hotkeys != null) _hotkeys.Dispose();
            if (_eqWindow != null)
            {
                _eqWindow.AllowClose = true;
                _eqWindow.Close();
                _eqWindow = null;
            }
            if (_updateWindow != null)
            {
                try { _updateWindow.Close(); } catch { }
                _updateWindow = null;
            }
            ReleaseCoughMute(false);
            StopArchiveRecording(false);
            ClearPendingTransition();
            AudioEngineNative.MMM_SfxStopAll();
            AudioEngineNative.MMM_PflStop();
            AudioEngineNative.MMM_RestoreProcessTreeVolumes();
            AudioEngineNative.MMM_DeckStop();
            AudioEngineNative.MMM_Stop();
            RestoreDefaultMicIfTakenOver();
            SaveSettings();
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                _trayIcon = null;
            }
        }

        private void Window_Deactivated(object sender, EventArgs e)
        {
            if (_captureKind != HotkeyCaptureKind.None) EndHotkeyCapture();
            if (_isPadDragging) FinishPadDrag(commit: false);
            else _padDragSourceSlot = -1;
            if (_isQueueDragging) FinishQueueDrag(commit: false);
            else _queueDragSourceIdx = -1;
            if (PopupAudioRouting != null && PopupAudioRouting.IsOpen)
                PopupAudioRouting.IsOpen = false;
            if (PopupPlayHistory != null && PopupPlayHistory.IsOpen)
                PopupPlayHistory.IsOpen = false;
            if (PlayQueuePopup != null && PlayQueuePopup.IsOpen)
                PlayQueuePopup.IsOpen = false;
            CloseExtLoopbackGlassOverlay();
            ReleaseCoughMute(false);
        }

        private void Window_LocationChanged(object sender, EventArgs e)
        {
            if (PopupAudioRouting != null && PopupAudioRouting.IsOpen)
                PopupAudioRouting.IsOpen = false;
            if (PopupPlayHistory != null && PopupPlayHistory.IsOpen)
                PopupPlayHistory.IsOpen = false;
            if (PlayQueuePopup != null && PlayQueuePopup.IsOpen)
                PlayQueuePopup.IsOpen = false;
        }

        // =================== Hotkeys ===================

        private void RegisterHotkeysIfEnabled()
        {
            if (_hotkeys == null) return;
            if (_isRunning && ChkHotkeys.IsChecked == true && _captureKind == HotkeyCaptureKind.None)
            {
                _hotkeys.RegisterAll(
                    _settings.SongSlots,
                    _settings.StopHotkeyModifiers, _settings.StopHotkeyVk, _settings.StopHotkeyDeviceId,
                    _settings.HardStopHotkeyModifiers, _settings.HardStopHotkeyVk, _settings.HardStopHotkeyDeviceId,
                    _settings.ModeMicOnlyHotkeyModifiers, _settings.ModeMicOnlyHotkeyVk, _settings.ModeMicOnlyHotkeyDeviceId,
                    _settings.ModeMicMusicHotkeyModifiers, _settings.ModeMicMusicHotkeyVk, _settings.ModeMicMusicHotkeyDeviceId,
                    _settings.ModeMusicOnlyHotkeyModifiers, _settings.ModeMusicOnlyHotkeyVk, _settings.ModeMusicOnlyHotkeyDeviceId,
                    _settings.ModeMasterMuteHotkeyModifiers, _settings.ModeMasterMuteHotkeyVk, _settings.ModeMasterMuteHotkeyDeviceId);
            }
            else
            {
                _hotkeys.UnregisterAll();
            }
        }

        private void UpdateStopHotkeyLabel()
        {
            bool isSongSlot = (_lastActiveSlot >= 0);
            bool isFolderTrack = (_lastDeckNativeSlot == SpecialSlotFolderTrack);
            bool isQueueFile = (_lastDeckNativeSlot == SpecialSlotQueueFile);
            bool isTimeSignal = (_lastDeckNativeSlot == SpecialSlotTimeSignal);
            bool canPause = isSongSlot || isFolderTrack || isQueueFile;
            if (BtnPlayPauseDeck != null)
            {
                if (TxtPlayPauseLabel != null) TxtPlayPauseLabel.Text = (canPause && _lastDeckPaused) ? "继续" : "播放";
                BtnPlayPauseDeck.IsEnabled = true;
                BtnPlayPauseDeck.Opacity = 1.0;
            }
            if (BtnPauseDeck != null)
            {
                if (TxtPauseLabel != null) TxtPauseLabel.Text = (canPause && _lastDeckPaused) ? "已暂停" : "暂停";
                BtnPauseDeck.IsEnabled = canPause;
                BtnPauseDeck.Opacity = 1.0;
            }
            UpdateTransportLampStates(_lastIsFadingOut);
            UpdateTransportHotkeyBadges();
            UpdateBottomMarkerButtons();
        }

        private void UpdateTransportLampStates(bool isFadingOut)
        {
            bool hasActive = (_lastActiveSlot >= 0 || _lastDeckNativeSlot == SpecialSlotFolderTrack || _lastDeckNativeSlot == SpecialSlotQueueFile || _lastDeckNativeSlot == SpecialSlotTimeSignal);
            bool isPlaying = hasActive && !_lastDeckPaused && !isFadingOut;
            bool isPaused = hasActive && _lastDeckPaused;
            bool isStopped = !hasActive;

            int lampKey = (isPlaying ? 1 : 0) | (isPaused ? 2 : 0) | (isStopped ? 4 : 0) | (isFadingOut ? 8 : 0);
            // Skip redundant 30Hz DP writes and ClearValue calls when static state has not changed
            if (!isPaused && !isFadingOut && lampKey == _lastLampStateKey) return;
            _lastLampStateKey = lampKey;

            // Play button: lit vibrant green ONLY when playing; calm matte otherwise
            if (BtnPlayPauseDeck != null)
            {
                if (isPlaying)
                {
                    BtnPlayPauseDeck.Background = BrushLampPlayLitBg;
                    BtnPlayPauseDeck.BorderBrush = BrushBtnPlayBorder;
                    BtnPlayPauseDeck.Foreground = Brushes.White;
                    ConsoleLamp.SetGlowBrush(BtnPlayPauseDeck, BrushLampGreenGlow);
                    ConsoleLamp.SetGlowOpacity(BtnPlayPauseDeck, 0.58);
                }
                else
                {
                    BtnPlayPauseDeck.Background = BrushLampPlayDimBg;
                    BtnPlayPauseDeck.BorderBrush = BrushLampPlayDimBorder;
                    BtnPlayPauseDeck.Foreground = BrushLampPlayDimFg;
                    ConsoleLamp.SetGlowBrush(BtnPlayPauseDeck, Brushes.Transparent);
                    ConsoleLamp.SetGlowOpacity(BtnPlayPauseDeck, 0.0);
                }
            }

            // Pause button: lit amber with gentle slow breathing pulse when paused; calm matte otherwise
            if (BtnPauseDeck != null)
            {
                if (isPaused)
                {
                    double pulse = 0.5 + 0.5 * Math.Sin(_blinkTick * 0.16);
                    BtnPauseDeck.Background = BrushLampPauseLitBg;
                    BtnPauseDeck.BorderBrush = BrushPflLitBorder;
                    BtnPauseDeck.Foreground = BrushTextLight;
                    BtnPauseDeck.Opacity = 0.86 + 0.14 * pulse;
                    ConsoleLamp.SetGlowBrush(BtnPauseDeck, BrushLampAmberGlow);
                    ConsoleLamp.SetGlowOpacity(BtnPauseDeck, 0.30 + 0.52 * pulse);
                }
                else
                {
                    BtnPauseDeck.Background = BrushLampPauseDimBg;
                    BtnPauseDeck.BorderBrush = BrushLampPauseDimBorder;
                    BtnPauseDeck.Foreground = BrushLampPauseDimFg;
                    BtnPauseDeck.Opacity = 1.0;
                    ConsoleLamp.SetGlowBrush(BtnPauseDeck, Brushes.Transparent);
                    ConsoleLamp.SetGlowOpacity(BtnPauseDeck, 0.0);
                }
            }

            // Stop button: steady warning red (non-flashing, non-glaring) when stopped/standby; calm matte otherwise
            if (BtnStopDeck != null)
            {
                if (isStopped)
                {
                    BtnStopDeck.Background = BrushLampStopLitBg;
                    BtnStopDeck.BorderBrush = BrushHealthMuteBorder;
                    BtnStopDeck.Foreground = Brushes.White;
                    ConsoleLamp.SetGlowBrush(BtnStopDeck, BrushLampRedGlow);
                    ConsoleLamp.SetGlowOpacity(BtnStopDeck, 0.34);
                }
                else
                {
                    BtnStopDeck.Background = BrushLampStopDimBg;
                    BtnStopDeck.BorderBrush = BrushLampStopDimBorder;
                    BtnStopDeck.Foreground = BrushLampStopDimFg;
                    ConsoleLamp.SetGlowBrush(BtnStopDeck, Brushes.Transparent);
                    ConsoleLamp.SetGlowOpacity(BtnStopDeck, 0.0);
                }
            }

            // Fade-out stop button: amber highlight gentle flash during active fade-out
            if (BtnFadeStop != null)
            {
                if (isFadingOut)
                {
                    double pulse = 0.5 + 0.5 * Math.Sin(_blinkTick * 0.42);
                    BtnFadeStop.Background = BrushPflLitBg;
                    BtnFadeStop.BorderBrush = BrushPflLitBorder;
                    BtnFadeStop.Foreground = BrushPflLitText;
                    ConsoleLamp.SetGlowBrush(BtnFadeStop, BrushLampAmberGlow);
                    ConsoleLamp.SetGlowOpacity(BtnFadeStop, 0.25 + 0.55 * pulse);
                }
                else
                {
                    BtnFadeStop.ClearValue(System.Windows.Controls.Control.BackgroundProperty);
                    BtnFadeStop.ClearValue(System.Windows.Controls.Control.BorderBrushProperty);
                    BtnFadeStop.ClearValue(System.Windows.Controls.Control.ForegroundProperty);
                    ConsoleLamp.SetGlowBrush(BtnFadeStop, Brushes.Transparent);
                    ConsoleLamp.SetGlowOpacity(BtnFadeStop, 0.0);
                }
            }
        }

        private static string BuildHotkeyBindingTooltip(string actionName, uint vk, string deviceId, string deviceTag, string emptyTip)
        {
            if (vk == 0) return emptyTip;
            if (!string.IsNullOrEmpty(deviceId))
            {
                string shortHw = GlobalHotkeyManager.FormatShortDeviceLabel(deviceId);
                string tagText = string.IsNullOrEmpty(deviceTag) ? "专属设备" : deviceTag;
                return string.Format("「{0}」已独立绑定：{1} ({2})\n仅该物理设备按此键生效，其它键盘/鼠标完全隔离；点击可重新改键",
                    actionName, tagText, shortHw);
            }
            return string.Format("「{0}」当前为默认热键（首次按下将自动锁定该物理键盘 ID；点击可立即改键并绑定指定设备）",
                actionName);
        }

        private void UpdateTransportHotkeyBadges()
        {
            if (PlayPauseKeyBadge == null || TxtPlayPauseKey == null || StopKeyBadge == null || TxtStopKey == null) return;

            if (_captureKind == HotkeyCaptureKind.PlayPause)
            {
                TxtPlayPauseKey.Text = "请按键...";
                TxtPlayPauseKey.Foreground = BrushKeyCapActiveText;
                PlayPauseKeyBadge.Background = BrushKeyCapActiveBg;
                PlayPauseKeyBadge.BorderBrush = BrushPadPauseBorder;
            }
            else
            {
                string ppLabel = _settings.StopHotkeyVk != 0
                    ? GlobalHotkeyManager.FormatKeyBadgeLabel(_settings.StopHotkeyModifiers, _settings.StopHotkeyVk, _settings.StopHotkeyDeviceLabel)
                    : "未设置";
                TxtPlayPauseKey.Text = ppLabel;
                TxtPlayPauseKey.Foreground = _settings.StopHotkeyVk != 0 ? BrushKeyCapText : BrushTextMuted;
                PlayPauseKeyBadge.Background = BrushKeyCapBg;
                PlayPauseKeyBadge.BorderBrush = BrushKeyCapBorder;
                PlayPauseKeyBadge.ToolTip = BuildHotkeyBindingTooltip(
                    "播放/暂停", _settings.StopHotkeyVk, _settings.StopHotkeyDeviceId, _settings.StopHotkeyDeviceLabel,
                    "点击自定义「播放/暂停」全局快捷键（按目标键盘/鼠标即可绑定该设备专属 ID）");
            }

            if (_captureKind == HotkeyCaptureKind.HardStop)
            {
                TxtStopKey.Text = "请按键...";
                TxtStopKey.Foreground = BrushKeyCapActiveText;
                StopKeyBadge.Background = BrushKeyCapActiveBg;
                StopKeyBadge.BorderBrush = BrushPadPauseBorder;
            }
            else
            {
                string stopLabel = _settings.HardStopHotkeyVk != 0
                    ? GlobalHotkeyManager.FormatKeyBadgeLabel(_settings.HardStopHotkeyModifiers, _settings.HardStopHotkeyVk, _settings.HardStopHotkeyDeviceLabel)
                    : "设热键";
                TxtStopKey.Text = stopLabel;
                TxtStopKey.Foreground = _settings.HardStopHotkeyVk != 0 ? BrushKeyCapStopText : BrushTextMuted;
                StopKeyBadge.Background = BrushKeyCapBg;
                StopKeyBadge.BorderBrush = _settings.HardStopHotkeyVk != 0 ? BrushKeyCapStopBorder : BrushKeyCapBorder;
                StopKeyBadge.ToolTip = BuildHotkeyBindingTooltip(
                    "停止", _settings.HardStopHotkeyVk, _settings.HardStopHotkeyDeviceId, _settings.HardStopHotkeyDeviceLabel,
                    "点击自定义「停止」全局快捷键（按目标键盘/鼠标即可绑定该设备专属 ID）");
            }
        }

        private void UpdateSingleModeKeyBadge(Border badge, TextBlock txt, string actionName, bool isCapturing, uint mods, uint vk, string deviceId, string deviceTag)
        {
            if (badge == null || txt == null) return;
            if (isCapturing)
            {
                txt.Text = "请按键...";
                txt.Foreground = BrushKeyCapActiveText;
                badge.Background = BrushKeyCapActiveBg;
                badge.BorderBrush = BrushPadPauseBorder;
            }
            else
            {
                txt.Text = vk != 0 ? GlobalHotkeyManager.FormatKeyBadgeLabel(mods, vk, deviceTag) : "未设置";
                txt.Foreground = vk != 0 ? BrushKeyCapText : BrushTextMuted;
                badge.Background = BrushKeyCapBg;
                badge.BorderBrush = BrushKeyCapBorder;
                badge.ToolTip = BuildHotkeyBindingTooltip(
                    actionName, vk, deviceId, deviceTag,
                    string.Format("点击自定义「{0}」全局快捷键（按目标键盘/鼠标即可绑定该设备专属 ID）", actionName));
            }
        }

        private void UpdateModeHotkeyBadges()
        {
            if (_settings == null) return;
            UpdateSingleModeKeyBadge(ModeMicOnlyKeyBadge, TxtModeMicOnlyKey, "仅麦克风",
                _captureKind == HotkeyCaptureKind.ModeMicOnly,
                _settings.ModeMicOnlyHotkeyModifiers, _settings.ModeMicOnlyHotkeyVk,
                _settings.ModeMicOnlyHotkeyDeviceId, _settings.ModeMicOnlyHotkeyDeviceLabel);
            UpdateSingleModeKeyBadge(ModeMicMusicKeyBadge, TxtModeMicMusicKey, "麦克风 + 音乐",
                _captureKind == HotkeyCaptureKind.ModeMicMusic,
                _settings.ModeMicMusicHotkeyModifiers, _settings.ModeMicMusicHotkeyVk,
                _settings.ModeMicMusicHotkeyDeviceId, _settings.ModeMicMusicHotkeyDeviceLabel);
            UpdateSingleModeKeyBadge(ModeMusicOnlyKeyBadge, TxtModeMusicOnlyKey, "仅音乐",
                _captureKind == HotkeyCaptureKind.ModeMusicOnly,
                _settings.ModeMusicOnlyHotkeyModifiers, _settings.ModeMusicOnlyHotkeyVk,
                _settings.ModeMusicOnlyHotkeyDeviceId, _settings.ModeMusicOnlyHotkeyDeviceLabel);
            UpdateSingleModeKeyBadge(ModeMasterMuteKeyBadge, TxtModeMasterMuteKey, "紧急静音",
                _captureKind == HotkeyCaptureKind.ModeMasterMute,
                _settings.ModeMasterMuteHotkeyModifiers, _settings.ModeMasterMuteHotkeyVk,
                _settings.ModeMasterMuteHotkeyDeviceId, _settings.ModeMasterMuteHotkeyDeviceLabel);
        }

        private void ModeMicOnlyKeyBadge_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            BeginModeHotkeyCapture(HotkeyCaptureKind.ModeMicOnly);
        }

        private void ModeMicMusicKeyBadge_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            BeginModeHotkeyCapture(HotkeyCaptureKind.ModeMicMusic);
        }

        private void ModeMusicOnlyKeyBadge_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            BeginModeHotkeyCapture(HotkeyCaptureKind.ModeMusicOnly);
        }

        private void ModeMasterMuteKeyBadge_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            BeginModeHotkeyCapture(HotkeyCaptureKind.ModeMasterMute);
        }

        private void BeginModeHotkeyCapture(HotkeyCaptureKind kind)
        {
            if (kind != HotkeyCaptureKind.ModeMicOnly &&
                kind != HotkeyCaptureKind.ModeMicMusic &&
                kind != HotkeyCaptureKind.ModeMusicOnly &&
                kind != HotkeyCaptureKind.ModeMasterMute) return;
            _captureKind = kind;
            _capturingHotkeySlot = -1;
            if (_hotkeys != null) _hotkeys.BeginCapture();
            UpdatePadKeyLabels();
            UpdateTransportHotkeyBadges();
            UpdateModeHotkeyBadges();
            string name = (kind == HotkeyCaptureKind.ModeMicOnly) ? "仅麦克风"
                : (kind == HotkeyCaptureKind.ModeMicMusic) ? "麦克风 + 音乐"
                : (kind == HotkeyCaptureKind.ModeMusicOnly) ? "仅音乐" : "紧急静音";
            TxtHotkeyHint.Text = string.Format("正在设置「{0}」快捷键：按键盘 / 鼠标侧键 / 外设键（Esc取消，Backspace清空）", name);
            TxtHotkeyHint.Foreground = BrushHintCapture;
        }

        private void PlayPauseKeyBadge_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            BeginTransportHotkeyCapture(HotkeyCaptureKind.PlayPause);
        }

        private void StopKeyBadge_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            BeginTransportHotkeyCapture(HotkeyCaptureKind.HardStop);
        }

        private void OnHotkeyPressed(int id, string deviceId, uint vk)
        {
            if (!_isRunning || _captureKind != HotkeyCaptureKind.None) return;
            if (id == GlobalHotkeyManager.IdModeMicOnly) SetMixMode(MixMode.MicOnly);
            else if (id == GlobalHotkeyManager.IdModeMicMusic) SetMixMode(MixMode.MicAndMusic);
            else if (id == GlobalHotkeyManager.IdModeMusicOnly) SetMixMode(MixMode.MusicOnly);
            else if (id == GlobalHotkeyManager.IdModeMasterMute) ToggleMasterMute();
            else if (id == GlobalHotkeyManager.IdDeckStop) TogglePlayPauseDeck();
            else if (id == GlobalHotkeyManager.IdDeckHardStop)
            {
                StopDeckPlayback();
                TxtFooterStatus.Text = "已通过快捷键停止歌曲并归零重置";
            }
            else if (id >= GlobalHotkeyManager.IdSlotBase)
            {
                int slotIdx = id - GlobalHotkeyManager.IdSlotBase;
                TriggerSlot(slotIdx, forceRestart: false);
            }
            AutoLockUnboundHotkeyIfNeeded(id, deviceId, vk);
        }

        private void AutoLockUnboundHotkeyIfNeeded(int id, string deviceId, uint vk)
        {
            if (string.IsNullOrWhiteSpace(deviceId) || _settings == null) return;
            string normDev = deviceId.Trim();
            string devKind = GlobalHotkeyManager.IsMouseVk(vk) ? "MOUSE" : (GlobalHotkeyManager.IsHidVk(vk) ? "HID" : "KBD");
            bool isJoy = GlobalHotkeyManager.IsJoystickVk(vk);
            string targetName = null;
            string finalLabel = null;
            bool changed = false;

            if (id >= GlobalHotkeyManager.IdSlotBase)
            {
                int idx = id - GlobalHotkeyManager.IdSlotBase;
                if (idx >= 0 && idx < _settings.SongSlots.Count)
                {
                    var s = _settings.SongSlots[idx];
                    if (s != null && s.HotkeyVk != 0 && string.IsNullOrEmpty(s.HotkeyDeviceId))
                    {
                        string devTag = isJoy ? string.Empty : _settings.GetOrAssignInputDeviceTag(normDev, devKind);
                        s.HotkeyDeviceId = normDev;
                        s.HotkeyDeviceLabel = devTag;
                        s.HotkeyLabel = GlobalHotkeyManager.FormatKeyBadgeLabel(s.HotkeyModifiers, s.HotkeyVk, devTag);
                        targetName = string.Format("槽位 {0:00}", idx + 1);
                        finalLabel = s.HotkeyLabel;
                        changed = true;
                        UpdatePadKeyLabels();
                    }
                }
            }
            else if (id == GlobalHotkeyManager.IdDeckStop && _settings.StopHotkeyVk != 0 && string.IsNullOrEmpty(_settings.StopHotkeyDeviceId))
            {
                string devTag = isJoy ? string.Empty : _settings.GetOrAssignInputDeviceTag(normDev, devKind);
                _settings.StopHotkeyDeviceId = normDev;
                _settings.StopHotkeyDeviceLabel = devTag;
                _settings.StopHotkeyLabel = GlobalHotkeyManager.FormatKeyBadgeLabel(_settings.StopHotkeyModifiers, _settings.StopHotkeyVk, devTag);
                targetName = "播放/暂停";
                finalLabel = _settings.StopHotkeyLabel;
                changed = true;
                UpdateTransportHotkeyBadges();
            }
            else if (id == GlobalHotkeyManager.IdDeckHardStop && _settings.HardStopHotkeyVk != 0 && string.IsNullOrEmpty(_settings.HardStopHotkeyDeviceId))
            {
                string devTag = isJoy ? string.Empty : _settings.GetOrAssignInputDeviceTag(normDev, devKind);
                _settings.HardStopHotkeyDeviceId = normDev;
                _settings.HardStopHotkeyDeviceLabel = devTag;
                _settings.HardStopHotkeyLabel = GlobalHotkeyManager.FormatKeyBadgeLabel(_settings.HardStopHotkeyModifiers, _settings.HardStopHotkeyVk, devTag);
                targetName = "停止";
                finalLabel = _settings.HardStopHotkeyLabel;
                changed = true;
                UpdateTransportHotkeyBadges();
            }
            else if (id == GlobalHotkeyManager.IdModeMicOnly && _settings.ModeMicOnlyHotkeyVk != 0 && string.IsNullOrEmpty(_settings.ModeMicOnlyHotkeyDeviceId))
            {
                string devTag = isJoy ? string.Empty : _settings.GetOrAssignInputDeviceTag(normDev, devKind);
                _settings.ModeMicOnlyHotkeyDeviceId = normDev;
                _settings.ModeMicOnlyHotkeyDeviceLabel = devTag;
                _settings.ModeMicOnlyHotkeyLabel = GlobalHotkeyManager.FormatKeyBadgeLabel(_settings.ModeMicOnlyHotkeyModifiers, _settings.ModeMicOnlyHotkeyVk, devTag);
                targetName = "仅麦克风";
                finalLabel = _settings.ModeMicOnlyHotkeyLabel;
                changed = true;
                UpdateModeHotkeyBadges();
            }
            else if (id == GlobalHotkeyManager.IdModeMicMusic && _settings.ModeMicMusicHotkeyVk != 0 && string.IsNullOrEmpty(_settings.ModeMicMusicHotkeyDeviceId))
            {
                string devTag = isJoy ? string.Empty : _settings.GetOrAssignInputDeviceTag(normDev, devKind);
                _settings.ModeMicMusicHotkeyDeviceId = normDev;
                _settings.ModeMicMusicHotkeyDeviceLabel = devTag;
                _settings.ModeMicMusicHotkeyLabel = GlobalHotkeyManager.FormatKeyBadgeLabel(_settings.ModeMicMusicHotkeyModifiers, _settings.ModeMicMusicHotkeyVk, devTag);
                targetName = "麦克风 + 音乐";
                finalLabel = _settings.ModeMicMusicHotkeyLabel;
                changed = true;
                UpdateModeHotkeyBadges();
            }
            else if (id == GlobalHotkeyManager.IdModeMusicOnly && _settings.ModeMusicOnlyHotkeyVk != 0 && string.IsNullOrEmpty(_settings.ModeMusicOnlyHotkeyDeviceId))
            {
                string devTag = isJoy ? string.Empty : _settings.GetOrAssignInputDeviceTag(normDev, devKind);
                _settings.ModeMusicOnlyHotkeyDeviceId = normDev;
                _settings.ModeMusicOnlyHotkeyDeviceLabel = devTag;
                _settings.ModeMusicOnlyHotkeyLabel = GlobalHotkeyManager.FormatKeyBadgeLabel(_settings.ModeMusicOnlyHotkeyModifiers, _settings.ModeMusicOnlyHotkeyVk, devTag);
                targetName = "仅音乐";
                finalLabel = _settings.ModeMusicOnlyHotkeyLabel;
                changed = true;
                UpdateModeHotkeyBadges();
            }
            else if (id == GlobalHotkeyManager.IdModeMasterMute && _settings.ModeMasterMuteHotkeyVk != 0 && string.IsNullOrEmpty(_settings.ModeMasterMuteHotkeyDeviceId))
            {
                string devTag = isJoy ? string.Empty : _settings.GetOrAssignInputDeviceTag(normDev, devKind);
                _settings.ModeMasterMuteHotkeyDeviceId = normDev;
                _settings.ModeMasterMuteHotkeyDeviceLabel = devTag;
                _settings.ModeMasterMuteHotkeyLabel = GlobalHotkeyManager.FormatKeyBadgeLabel(_settings.ModeMasterMuteHotkeyModifiers, _settings.ModeMasterMuteHotkeyVk, devTag);
                targetName = "紧急静音";
                finalLabel = _settings.ModeMasterMuteHotkeyLabel;
                changed = true;
                UpdateModeHotkeyBadges();
            }

            if (changed)
            {
                if (_hotkeys != null) _hotkeys.UpdateBindingDeviceId(id, normDev);
                SaveSettings();
                TxtFooterStatus.Text = string.Format("已自动锁定 {0} → {1}（其它键盘/鼠标按此键不再触发）", targetName, finalLabel);
            }
        }

        private void BeginHotkeyCapture(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= _settings.SongSlots.Count) return;
            _captureKind = HotkeyCaptureKind.Slot;
            _capturingHotkeySlot = slotIndex;
            if (_hotkeys != null) _hotkeys.BeginCapture();
            UpdatePadKeyLabels();
            UpdateTransportHotkeyBadges();
            UpdateModeHotkeyBadges();
            TxtHotkeyHint.Text = string.Format("正在设置槽位 {0:00} 快捷键：按键盘 / 鼠标侧键 / 外设键（Esc取消，Backspace清空）", slotIndex + 1);
            TxtHotkeyHint.Foreground = BrushHintCapture;
        }

        private void BeginTransportHotkeyCapture(HotkeyCaptureKind kind)
        {
            if (kind != HotkeyCaptureKind.PlayPause && kind != HotkeyCaptureKind.HardStop) return;
            _captureKind = kind;
            _capturingHotkeySlot = -1;
            if (_hotkeys != null) _hotkeys.BeginCapture();
            UpdatePadKeyLabels();
            UpdateTransportHotkeyBadges();
            UpdateModeHotkeyBadges();
            string name = (kind == HotkeyCaptureKind.PlayPause) ? "播放/暂停" : "停止";
            TxtHotkeyHint.Text = string.Format("正在设置「{0}」快捷键：按键盘 / 鼠标侧键 / 外设键（Esc取消，Backspace清空）", name);
            TxtHotkeyHint.Foreground = BrushHintCapture;
        }

        private void EndHotkeyCapture()
        {
            _captureKind = HotkeyCaptureKind.None;
            _capturingHotkeySlot = -1;
            if (_hotkeys != null) _hotkeys.EndCapture();
            UpdatePadKeyLabels();
            UpdateTransportHotkeyBadges();
            UpdateModeHotkeyBadges();
            TxtHotkeyHint.Text = "点标签按目标设备绑定 · 首次按键自动识别并隔离多键盘";
            TxtHotkeyHint.Foreground = BrushHintIdle;
            RegisterHotkeysIfEnabled();
        }

        private void OnRawInputCaptured(uint mods, uint vk, string deviceName)
        {
            if (_captureKind == HotkeyCaptureKind.None) return;
            string normDev = (deviceName ?? string.Empty).Trim();
            CommitCapturedHotkey(mods, vk, normDev);
        }

        private void Window_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            uint vk = 0;
            if (e.ChangedButton == MouseButton.Middle) vk = GlobalHotkeyManager.VK_MBUTTON;
            else if (e.ChangedButton == MouseButton.XButton1) vk = GlobalHotkeyManager.VK_XBUTTON1;
            else if (e.ChangedButton == MouseButton.XButton2) vk = GlobalHotkeyManager.VK_XBUTTON2;
            if (vk == 0) return;

            if (_captureKind != HotkeyCaptureKind.None)
            {
                // Suppress WPF default action, let WM_INPUT (RIM_TYPEMOUSE) deliver exact hardware DeviceId!
                e.Handled = true;
                return;
            }
            else if (unchecked(Environment.TickCount - (int)_lastCaptureTickMs) >= 0 &&
                     unchecked(Environment.TickCount - (int)_lastCaptureTickMs) < 150)
            {
                e.Handled = true;
            }
        }

        private static bool IsSameHardwareBinding(uint m1, uint v1, string d1, uint m2, uint v2, string d2)
        {
            if (v1 != v2 || m1 != m2) return false;
            return string.Equals((d1 ?? string.Empty).Trim(), (d2 ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase);
        }

        private void ClearCapturedHotkey()
        {
            var kind = _captureKind;
            int slotIdx = _capturingHotkeySlot;
            string msg = string.Empty;

            if (kind == HotkeyCaptureKind.Slot && slotIdx >= 0 && slotIdx < _settings.SongSlots.Count)
            {
                _settings.SongSlots[slotIdx].HotkeyModifiers = 0;
                _settings.SongSlots[slotIdx].HotkeyVk = 0;
                _settings.SongSlots[slotIdx].HotkeyLabel = string.Empty;
                _settings.SongSlots[slotIdx].HotkeyDeviceId = string.Empty;
                _settings.SongSlots[slotIdx].HotkeyDeviceLabel = string.Empty;
                msg = string.Format("已清空槽位 {0:00} 的快捷键", slotIdx + 1);
            }
            else if (kind == HotkeyCaptureKind.PlayPause)
            {
                _settings.StopHotkeyModifiers = 0;
                _settings.StopHotkeyVk = 0;
                _settings.StopHotkeyLabel = string.Empty;
                _settings.StopHotkeyDeviceId = string.Empty;
                _settings.StopHotkeyDeviceLabel = string.Empty;
                _settings.PlayPauseHotkeyCleared = true;
                msg = "已清空「播放/暂停」的快捷键";
            }
            else if (kind == HotkeyCaptureKind.HardStop)
            {
                _settings.HardStopHotkeyModifiers = 0;
                _settings.HardStopHotkeyVk = 0;
                _settings.HardStopHotkeyLabel = string.Empty;
                _settings.HardStopHotkeyDeviceId = string.Empty;
                _settings.HardStopHotkeyDeviceLabel = string.Empty;
                msg = "已清空「停止」的快捷键";
            }
            else if (kind == HotkeyCaptureKind.ModeMicOnly)
            {
                _settings.ModeMicOnlyHotkeyModifiers = 0;
                _settings.ModeMicOnlyHotkeyVk = 0;
                _settings.ModeMicOnlyHotkeyLabel = string.Empty;
                _settings.ModeMicOnlyHotkeyDeviceId = string.Empty;
                _settings.ModeMicOnlyHotkeyDeviceLabel = string.Empty;
                _settings.ModeMicOnlyHotkeyCleared = true;
                msg = "已清空「仅麦克风」的快捷键";
            }
            else if (kind == HotkeyCaptureKind.ModeMicMusic)
            {
                _settings.ModeMicMusicHotkeyModifiers = 0;
                _settings.ModeMicMusicHotkeyVk = 0;
                _settings.ModeMicMusicHotkeyLabel = string.Empty;
                _settings.ModeMicMusicHotkeyDeviceId = string.Empty;
                _settings.ModeMicMusicHotkeyDeviceLabel = string.Empty;
                _settings.ModeMicMusicHotkeyCleared = true;
                msg = "已清空「麦克风 + 音乐」的快捷键";
            }
            else if (kind == HotkeyCaptureKind.ModeMusicOnly)
            {
                _settings.ModeMusicOnlyHotkeyModifiers = 0;
                _settings.ModeMusicOnlyHotkeyVk = 0;
                _settings.ModeMusicOnlyHotkeyLabel = string.Empty;
                _settings.ModeMusicOnlyHotkeyDeviceId = string.Empty;
                _settings.ModeMusicOnlyHotkeyDeviceLabel = string.Empty;
                _settings.ModeMusicOnlyHotkeyCleared = true;
                msg = "已清空「仅音乐」的快捷键";
            }
            else if (kind == HotkeyCaptureKind.ModeMasterMute)
            {
                _settings.ModeMasterMuteHotkeyModifiers = 0;
                _settings.ModeMasterMuteHotkeyVk = 0;
                _settings.ModeMasterMuteHotkeyLabel = string.Empty;
                _settings.ModeMasterMuteHotkeyDeviceId = string.Empty;
                _settings.ModeMasterMuteHotkeyDeviceLabel = string.Empty;
                _settings.ModeMasterMuteHotkeyCleared = true;
                msg = "已清空「紧急静音」的快捷键";
            }

            SaveSettings();
            EndHotkeyCapture();
            if (!string.IsNullOrEmpty(msg)) TxtFooterStatus.Text = msg;
        }

        private void CommitCapturedHotkey(uint mods, uint vk, string deviceId)
        {
            if (_captureKind == HotkeyCaptureKind.None || vk == 0) return;
            var kind = _captureKind;
            int slotIdx = _capturingHotkeySlot;
            string normDevId = (deviceId ?? string.Empty).Trim();
            string devKind = GlobalHotkeyManager.IsMouseVk(vk) ? "MOUSE" : (GlobalHotkeyManager.IsHidVk(vk) ? "HID" : "KBD");
            bool isJoy = GlobalHotkeyManager.IsJoystickVk(vk);
            string devTag = (!string.IsNullOrEmpty(normDevId) && !isJoy)
                ? _settings.GetOrAssignInputDeviceTag(normDevId, devKind)
                : string.Empty;
            string label = GlobalHotkeyManager.FormatKeyBadgeLabel(mods, vk, devTag);
            string clearedOwner = null;

            // Deduplicate ONLY bindings on the EXACT SAME physical hardware DeviceId
            // so two keyboards or two mice can independently bind the same key!
            for (int i = 0; i < _settings.SongSlots.Count; i++)
            {
                if (kind == HotkeyCaptureKind.Slot && i == slotIdx) continue;
                var s = _settings.SongSlots[i];
                if (IsSameHardwareBinding(s.HotkeyModifiers, s.HotkeyVk, s.HotkeyDeviceId, mods, vk, normDevId))
                {
                    s.HotkeyModifiers = 0;
                    s.HotkeyVk = 0;
                    s.HotkeyLabel = string.Empty;
                    s.HotkeyDeviceId = string.Empty;
                    s.HotkeyDeviceLabel = string.Empty;
                    clearedOwner = string.Format("槽位 {0:00}", i + 1);
                }
            }
            if (kind != HotkeyCaptureKind.PlayPause &&
                IsSameHardwareBinding(_settings.StopHotkeyModifiers, _settings.StopHotkeyVk, _settings.StopHotkeyDeviceId, mods, vk, normDevId))
            {
                _settings.StopHotkeyModifiers = 0;
                _settings.StopHotkeyVk = 0;
                _settings.StopHotkeyLabel = string.Empty;
                _settings.StopHotkeyDeviceId = string.Empty;
                _settings.StopHotkeyDeviceLabel = string.Empty;
                _settings.PlayPauseHotkeyCleared = true;
                clearedOwner = "播放/暂停";
            }
            if (kind != HotkeyCaptureKind.HardStop &&
                IsSameHardwareBinding(_settings.HardStopHotkeyModifiers, _settings.HardStopHotkeyVk, _settings.HardStopHotkeyDeviceId, mods, vk, normDevId))
            {
                _settings.HardStopHotkeyModifiers = 0;
                _settings.HardStopHotkeyVk = 0;
                _settings.HardStopHotkeyLabel = string.Empty;
                _settings.HardStopHotkeyDeviceId = string.Empty;
                _settings.HardStopHotkeyDeviceLabel = string.Empty;
                clearedOwner = "停止";
            }
            if (kind != HotkeyCaptureKind.ModeMicOnly &&
                IsSameHardwareBinding(_settings.ModeMicOnlyHotkeyModifiers, _settings.ModeMicOnlyHotkeyVk, _settings.ModeMicOnlyHotkeyDeviceId, mods, vk, normDevId))
            {
                _settings.ModeMicOnlyHotkeyModifiers = 0;
                _settings.ModeMicOnlyHotkeyVk = 0;
                _settings.ModeMicOnlyHotkeyLabel = string.Empty;
                _settings.ModeMicOnlyHotkeyDeviceId = string.Empty;
                _settings.ModeMicOnlyHotkeyDeviceLabel = string.Empty;
                _settings.ModeMicOnlyHotkeyCleared = true;
                clearedOwner = "仅麦克风";
            }
            if (kind != HotkeyCaptureKind.ModeMicMusic &&
                IsSameHardwareBinding(_settings.ModeMicMusicHotkeyModifiers, _settings.ModeMicMusicHotkeyVk, _settings.ModeMicMusicHotkeyDeviceId, mods, vk, normDevId))
            {
                _settings.ModeMicMusicHotkeyModifiers = 0;
                _settings.ModeMicMusicHotkeyVk = 0;
                _settings.ModeMicMusicHotkeyLabel = string.Empty;
                _settings.ModeMicMusicHotkeyDeviceId = string.Empty;
                _settings.ModeMicMusicHotkeyDeviceLabel = string.Empty;
                _settings.ModeMicMusicHotkeyCleared = true;
                clearedOwner = "麦克风 + 音乐";
            }
            if (kind != HotkeyCaptureKind.ModeMusicOnly &&
                IsSameHardwareBinding(_settings.ModeMusicOnlyHotkeyModifiers, _settings.ModeMusicOnlyHotkeyVk, _settings.ModeMusicOnlyHotkeyDeviceId, mods, vk, normDevId))
            {
                _settings.ModeMusicOnlyHotkeyModifiers = 0;
                _settings.ModeMusicOnlyHotkeyVk = 0;
                _settings.ModeMusicOnlyHotkeyLabel = string.Empty;
                _settings.ModeMusicOnlyHotkeyDeviceId = string.Empty;
                _settings.ModeMusicOnlyHotkeyDeviceLabel = string.Empty;
                _settings.ModeMusicOnlyHotkeyCleared = true;
                clearedOwner = "仅音乐";
            }
            if (kind != HotkeyCaptureKind.ModeMasterMute &&
                IsSameHardwareBinding(_settings.ModeMasterMuteHotkeyModifiers, _settings.ModeMasterMuteHotkeyVk, _settings.ModeMasterMuteHotkeyDeviceId, mods, vk, normDevId))
            {
                _settings.ModeMasterMuteHotkeyModifiers = 0;
                _settings.ModeMasterMuteHotkeyVk = 0;
                _settings.ModeMasterMuteHotkeyLabel = string.Empty;
                _settings.ModeMasterMuteHotkeyDeviceId = string.Empty;
                _settings.ModeMasterMuteHotkeyDeviceLabel = string.Empty;
                _settings.ModeMasterMuteHotkeyCleared = true;
                clearedOwner = "紧急静音";
            }

            string targetName = string.Empty;
            if (kind == HotkeyCaptureKind.Slot && slotIdx >= 0 && slotIdx < _settings.SongSlots.Count)
            {
                _settings.SongSlots[slotIdx].HotkeyModifiers = mods;
                _settings.SongSlots[slotIdx].HotkeyVk = vk;
                _settings.SongSlots[slotIdx].HotkeyLabel = label;
                _settings.SongSlots[slotIdx].HotkeyDeviceId = normDevId;
                _settings.SongSlots[slotIdx].HotkeyDeviceLabel = devTag;
                targetName = string.Format("槽位 {0:00}", slotIdx + 1);
            }
            else if (kind == HotkeyCaptureKind.PlayPause)
            {
                _settings.StopHotkeyModifiers = mods;
                _settings.StopHotkeyVk = vk;
                _settings.StopHotkeyLabel = label;
                _settings.StopHotkeyDeviceId = normDevId;
                _settings.StopHotkeyDeviceLabel = devTag;
                _settings.PlayPauseHotkeyCleared = false;
                targetName = "播放/暂停";
            }
            else if (kind == HotkeyCaptureKind.HardStop)
            {
                _settings.HardStopHotkeyModifiers = mods;
                _settings.HardStopHotkeyVk = vk;
                _settings.HardStopHotkeyLabel = label;
                _settings.HardStopHotkeyDeviceId = normDevId;
                _settings.HardStopHotkeyDeviceLabel = devTag;
                targetName = "停止";
            }
            else if (kind == HotkeyCaptureKind.ModeMicOnly)
            {
                _settings.ModeMicOnlyHotkeyModifiers = mods;
                _settings.ModeMicOnlyHotkeyVk = vk;
                _settings.ModeMicOnlyHotkeyLabel = label;
                _settings.ModeMicOnlyHotkeyDeviceId = normDevId;
                _settings.ModeMicOnlyHotkeyDeviceLabel = devTag;
                _settings.ModeMicOnlyHotkeyCleared = false;
                targetName = "仅麦克风";
            }
            else if (kind == HotkeyCaptureKind.ModeMicMusic)
            {
                _settings.ModeMicMusicHotkeyModifiers = mods;
                _settings.ModeMicMusicHotkeyVk = vk;
                _settings.ModeMicMusicHotkeyLabel = label;
                _settings.ModeMicMusicHotkeyDeviceId = normDevId;
                _settings.ModeMicMusicHotkeyDeviceLabel = devTag;
                _settings.ModeMicMusicHotkeyCleared = false;
                targetName = "麦克风 + 音乐";
            }
            else if (kind == HotkeyCaptureKind.ModeMusicOnly)
            {
                _settings.ModeMusicOnlyHotkeyModifiers = mods;
                _settings.ModeMusicOnlyHotkeyVk = vk;
                _settings.ModeMusicOnlyHotkeyLabel = label;
                _settings.ModeMusicOnlyHotkeyDeviceId = normDevId;
                _settings.ModeMusicOnlyHotkeyDeviceLabel = devTag;
                _settings.ModeMusicOnlyHotkeyCleared = false;
                targetName = "仅音乐";
            }
            else if (kind == HotkeyCaptureKind.ModeMasterMute)
            {
                _settings.ModeMasterMuteHotkeyModifiers = mods;
                _settings.ModeMasterMuteHotkeyVk = vk;
                _settings.ModeMasterMuteHotkeyLabel = label;
                _settings.ModeMasterMuteHotkeyDeviceId = normDevId;
                _settings.ModeMasterMuteHotkeyDeviceLabel = devTag;
                _settings.ModeMasterMuteHotkeyCleared = false;
                targetName = "紧急静音";
            }

            _lastCaptureTickMs = Environment.TickCount;
            SaveSettings();
            EndHotkeyCapture();
            string hwHint = !string.IsNullOrEmpty(normDevId) && !isJoy
                ? string.Format("，已锁定硬件设备 {0}，其它键盘/鼠标不会串键", GlobalHotkeyManager.FormatShortDeviceLabel(normDevId))
                : string.Empty;
            TxtFooterStatus.Text = string.IsNullOrEmpty(clearedOwner)
                ? string.Format("{0} 快捷键已绑定：{1}{2}", targetName, label, hwHint)
                : string.Format("{0} 快捷键已绑定：{1}（已解除同设备原绑定：{2}{3}）", targetName, label, clearedOwner, hwHint);
        }

        private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            Key rawKey = (e.Key == Key.System) ? e.SystemKey : e.Key;
            if (rawKey == Key.Escape)
            {
                if (_isPadDragging)
                {
                    FinishPadDrag(commit: false);
                    e.Handled = true;
                    return;
                }
                if (_isQueueDragging)
                {
                    FinishQueueDrag(commit: false);
                    e.Handled = true;
                    return;
                }
                bool anyCmbOpen = (CmbMicDevice != null && CmbMicDevice.IsDropDownOpen) ||
                                  (CmbOutputDevice != null && CmbOutputDevice.IsDropDownOpen) ||
                                  (CmbMonitorDevice != null && CmbMonitorDevice.IsDropDownOpen) ||
                                  (CmbProcessSource != null && CmbProcessSource.IsDropDownOpen) ||
                                  (CmbLoopbackDevice != null && CmbLoopbackDevice.IsDropDownOpen);
                if (!anyCmbOpen)
                {
                    if (ExtLoopbackGlassOverlay != null && ExtLoopbackGlassOverlay.Visibility == Visibility.Visible)
                    {
                        CloseExtLoopbackGlassOverlay();
                        e.Handled = true;
                        return;
                    }
                    if (PopupAudioRouting != null && PopupAudioRouting.IsOpen)
                    {
                        PopupAudioRouting.IsOpen = false;
                        e.Handled = true;
                        return;
                    }
                    if (PlayQueuePopup != null && PlayQueuePopup.IsOpen)
                    {
                        PlayQueuePopup.IsOpen = false;
                        e.Handled = true;
                        return;
                    }
                    if (PopupPlayHistory != null && PopupPlayHistory.IsOpen)
                    {
                        PopupPlayHistory.IsOpen = false;
                        e.Handled = true;
                        return;
                    }
                }
            }
            if (_captureKind == HotkeyCaptureKind.None)
            {
                if (unchecked(Environment.TickCount - (int)_lastCaptureTickMs) >= 0 &&
                    unchecked(Environment.TickCount - (int)_lastCaptureTickMs) < 150)
                {
                    e.Handled = true;
                }
                return;
            }
            e.Handled = true;

            Key key = rawKey;
            if (key == Key.Escape)
            {
                EndHotkeyCapture();
                return;
            }
            if (key == Key.Back || key == Key.Delete)
            {
                ClearCapturedHotkey();
                return;
            }
            // ALWAYS let WM_INPUT (OnRawInputCaptured) commit keys so every binding carries its exact physical DeviceId.
        }

        private void BtnResetHotkeys_Click(object sender, RoutedEventArgs e)
        {
            for (int i = 0; i < _settings.SongSlots.Count; i++)
            {
                _settings.SongSlots[i].AssignDefaultNumpadKey(i);
            }
            _settings.StopHotkeyModifiers = 0;
            _settings.StopHotkeyVk = 0x60;
            _settings.StopHotkeyLabel = "Num0";
            _settings.StopHotkeyDeviceId = string.Empty;
            _settings.StopHotkeyDeviceLabel = string.Empty;
            _settings.PlayPauseHotkeyCleared = false;
            _settings.HardStopHotkeyModifiers = 0;
            _settings.HardStopHotkeyVk = 0;
            _settings.HardStopHotkeyLabel = string.Empty;
            _settings.HardStopHotkeyDeviceId = string.Empty;
            _settings.HardStopHotkeyDeviceLabel = string.Empty;
            _settings.ModeMicOnlyHotkeyModifiers = 6;
            _settings.ModeMicOnlyHotkeyVk = 0x31;
            _settings.ModeMicOnlyHotkeyLabel = "Ctrl+Shift+1";
            _settings.ModeMicOnlyHotkeyDeviceId = string.Empty;
            _settings.ModeMicOnlyHotkeyDeviceLabel = string.Empty;
            _settings.ModeMicOnlyHotkeyCleared = false;
            _settings.ModeMicMusicHotkeyModifiers = 6;
            _settings.ModeMicMusicHotkeyVk = 0x32;
            _settings.ModeMicMusicHotkeyLabel = "Ctrl+Shift+2";
            _settings.ModeMicMusicHotkeyDeviceId = string.Empty;
            _settings.ModeMicMusicHotkeyDeviceLabel = string.Empty;
            _settings.ModeMicMusicHotkeyCleared = false;
            _settings.ModeMusicOnlyHotkeyModifiers = 6;
            _settings.ModeMusicOnlyHotkeyVk = 0x33;
            _settings.ModeMusicOnlyHotkeyLabel = "Ctrl+Shift+3";
            _settings.ModeMusicOnlyHotkeyDeviceId = string.Empty;
            _settings.ModeMusicOnlyHotkeyDeviceLabel = string.Empty;
            _settings.ModeMusicOnlyHotkeyCleared = false;
            _settings.ModeMasterMuteHotkeyModifiers = 6;
            _settings.ModeMasterMuteHotkeyVk = 0x34;
            _settings.ModeMasterMuteHotkeyLabel = "Ctrl+Shift+4";
            _settings.ModeMasterMuteHotkeyDeviceId = string.Empty;
            _settings.ModeMasterMuteHotkeyDeviceLabel = string.Empty;
            _settings.ModeMasterMuteHotkeyCleared = false;
            SaveSettings();
            EndHotkeyCapture();
            UpdateStopHotkeyLabel();
            TxtFooterStatus.Text = "已恢复默认通用快捷键（重新点击任意标签按键即可绑定专属物理设备 ID）";
        }

        // =================== Soundboard Song Pads ===================

        private void RebuildSongPads()
        {
            if (!_isPadDragging) _padDragSourceSlot = -1;
            int savedTopSlot = SongPadsScrollViewer != null
                ? (int)Math.Round(SongPadsScrollViewer.VerticalOffset / CurrentPadPitch)
                : 0;

            SongPadsPanel.Children.Clear();
            _padUis.Clear();

            for (int i = 0; i < _settings.SongSlots.Count; i++)
            {
                int slotIndex = i;
                var slot = _settings.SongSlots[i];
                Color accent = PadPalette[i % PadPalette.Length];
                bool isLast = (i == _settings.SongSlots.Count - 1);
                var refs = CreatePadElement(slotIndex, slot, accent, isLast);
                _padUis.Add(refs);
                SongPadsPanel.Children.Add(refs.RootBorder);
            }

            TxtSlotCount.Text = string.Format("{0} 个候选槽", _settings.SongSlots.Count);
            BtnRemoveSlot.IsEnabled = _settings.SongSlots.Count > 1;
            BtnAddSlot.IsEnabled = _settings.SongSlots.Count < 20;
            UpdatePadKeyLabels();
            UpdatePadHighlights(_lastActiveSlot, _lastDeckPaused, _lastDeckPosMs, _lastDeckDurMs);
            UpdatePlayQueueVisuals();

            Dispatcher.BeginInvoke(new Action(() =>
            {
                UpdateSongPadsViewportSnap(savedTopSlot);
            }), DispatcherPriority.Loaded);
        }

        private void EnsureSlotDurationsProbed()
        {
            if (_settings == null || _settings.SongSlots == null) return;
            bool updated = false;
            foreach (var slot in _settings.SongSlots)
            {
                if (!string.IsNullOrEmpty(slot.FilePath) && File.Exists(slot.FilePath) && slot.DurationMs <= 0)
                {
                    int dur = AudioEngineNative.MMM_ProbeAudioDurationMs(slot.FilePath);
                    if (dur > 0)
                    {
                        slot.DurationMs = dur;
                        updated = true;
                    }
                }
            }
            if (updated) _settings.Save();
        }

        private void InitTransportWaveformEvents()
        {
            TransportWaveform.SeekPreview += ratio =>
            {
                if (_lastDeckNativeSlot == SpecialSlotFolderTrack || _lastDeckNativeSlot == SpecialSlotQueueFile)
                {
                    int fDurMs = _lastDeckDurMs > 0 ? _lastDeckDurMs : (_lastDeckNativeSlot == SpecialSlotQueueFile ? _activeQueueFileDurMs : _autoFolderDurMs);
                    if (fDurMs <= 0) return;
                    int fTargetMs = (int)Math.Round(ratio * fDurMs);
                    TxtNowTime.Text = string.Format("{0} / {1}", FormatMs(fTargetMs), FormatMs(fDurMs));
                    if (TxtNowRemaining != null) TxtNowRemaining.Text = string.Format("剩余 {0}", FormatMs(Math.Max(0, fDurMs - fTargetMs)));
                    return;
                }
                if (_lastActiveSlot < 0 || _lastActiveSlot >= _settings.SongSlots.Count) return;
                var slot = _settings.SongSlots[_lastActiveSlot];
                int durMs = _lastDeckDurMs > 0 ? _lastDeckDurMs : slot.DurationMs;
                if (durMs <= 0) return;
                int targetMs = (int)Math.Round(ratio * durMs);
                int effEndMs = GetEffectiveEndMs(slot, durMs);
                int effDurMs = Math.Max(0, effEndMs - Math.Max(0, slot.StartPositionMs));
                int effPosMs = Math.Max(0, Math.Min(effDurMs, targetMs - Math.Max(0, slot.StartPositionMs)));
                TxtNowTime.Text = string.Format("{0} / {1}", FormatMs(effPosMs), FormatMs(effDurMs));
                if (TxtNowRemaining != null)
                {
                    TxtNowRemaining.Text = string.Format("剩余 {0}", FormatMs(Math.Max(0, effEndMs - targetMs)));
                }
            };
            TransportWaveform.SeekCommitted += ratio =>
            {
                if (_lastDeckNativeSlot == SpecialSlotFolderTrack || _lastDeckNativeSlot == SpecialSlotQueueFile)
                {
                    int fDurMs = _lastDeckDurMs > 0 ? _lastDeckDurMs : (_lastDeckNativeSlot == SpecialSlotQueueFile ? _activeQueueFileDurMs : _autoFolderDurMs);
                    if (fDurMs <= 0) return;
                    int fTargetMs = Math.Max(0, Math.Min(fDurMs > 100 ? fDurMs - 50 : fDurMs, (int)Math.Round(ratio * fDurMs)));
                    AudioEngineNative.MMM_DeckSeek(fTargetMs);
                    _lastDeckPosMs = fTargetMs;
                    TxtFooterStatus.Text = string.Format(_lastDeckNativeSlot == SpecialSlotQueueFile ? "已跳转待播曲目：{0}" : "已跳转节目单：{0}", FormatMs(fTargetMs));
                    return;
                }
                if (_lastActiveSlot < 0 || _lastActiveSlot >= _settings.SongSlots.Count) return;
                var slot = _settings.SongSlots[_lastActiveSlot];
                int durMs = _lastDeckDurMs > 0 ? _lastDeckDurMs : slot.DurationMs;
                if (durMs <= 0) return;
                int effEndMs = GetEffectiveEndMs(slot, durMs);
                int targetMs = Math.Max(Math.Max(0, slot.StartPositionMs),
                    Math.Min(effEndMs > 100 ? effEndMs - 50 : effEndMs, (int)Math.Round(ratio * durMs)));
                AudioEngineNative.MMM_DeckSeek(targetMs);
                _lastDeckPosMs = targetMs;
                RefreshSinglePadSeekVisual(_lastActiveSlot);
                TxtFooterStatus.Text = string.Format("已跳转到 [{0:00}] {1}", _lastActiveSlot + 1, FormatMs(targetMs));
            };
            TransportWaveform.TrimPreview += (sR, eR) =>
            {
                if (_lastActiveSlot >= 0) PreviewSlotTrim(_lastActiveSlot, sR, eR);
            };
            TransportWaveform.TrimCommitted += (sR, eR) =>
            {
                if (_lastActiveSlot >= 0) ApplySlotTrim(_lastActiveSlot, sR, eR);
            };
        }

        private static int GetEffectiveEndMs(SongSlotConfig slot, int rawDurMs)
        {
            if (slot == null) return Math.Max(0, rawDurMs);
            if (slot.EndPositionMs > slot.StartPositionMs + 500 &&
                (rawDurMs <= 0 || slot.EndPositionMs < rawDurMs - 50))
            {
                return slot.EndPositionMs;
            }
            return Math.Max(0, rawDurMs);
        }

        private static int GetEffectiveDurationMs(SongSlotConfig slot, int rawDurMs)
        {
            if (slot == null) return Math.Max(0, rawDurMs);
            int effEnd = GetEffectiveEndMs(slot, rawDurMs);
            int start = Math.Max(0, slot.StartPositionMs);
            return Math.Max(0, effEnd - start);
        }

        private static double GetTrimEndRatio(SongSlotConfig slot, int rawDurMs)
        {
            if (slot == null || rawDurMs <= 0) return 1.0;
            int effEnd = GetEffectiveEndMs(slot, rawDurMs);
            if (effEnd <= 0 || effEnd >= rawDurMs - 50) return 1.0;
            return Math.Max(0.015, Math.Min(1.0, (double)effEnd / rawDurMs));
        }

        private bool IsSlotTrimDragging(int slotIndex)
        {
            if (slotIndex < 0) return false;
            bool padDrag = (slotIndex < _padUis.Count && _padUis[slotIndex].Waveform != null && _padUis[slotIndex].Waveform.IsTrimDragging);
            bool barDrag = (_lastActiveSlot == slotIndex && TransportWaveform != null && TransportWaveform.IsTrimDragging);
            return padDrag || barDrag;
        }

        private void PreviewSlotTrim(int slotIndex, double startRatio, double endRatio)
        {
            if (slotIndex < 0 || slotIndex >= _settings.SongSlots.Count) return;
            var slot = _settings.SongSlots[slotIndex];
            int durMs = GetSlotDurationMs(slotIndex);
            if (durMs <= 0) return;

            _liveTrimPreviewSlot = slotIndex;
            _liveTrimPreviewStartRatio = startRatio;
            _liveTrimPreviewEndRatio = endRatio;

            int newStartMs = startRatio <= 0.008 ? 0 : (int)Math.Round(startRatio * durMs);
            int newEndMs = endRatio >= 0.992 ? durMs : (int)Math.Round(endRatio * durMs);
            if (newEndMs < newStartMs + 500) newEndMs = Math.Min(durMs, newStartMs + 500);
            int effDurMs = Math.Max(0, newEndMs - newStartMs);

            if (slotIndex < _padUis.Count)
            {
                var ui = _padUis[slotIndex];
                if (ui.TxtTotalTime != null)
                {
                    ui.TxtTotalTime.Text = FormatMs(effDurMs);
                    ui.TxtTotalTime.Foreground = (newStartMs > 0 || newEndMs < durMs - 50) ? BrushPadTimePlay : BrushPadTimeIdle;
                }
                if (!ui.Waveform.IsTrimDragging)
                {
                    double pR = (_lastActiveSlot == slotIndex && durMs > 0) ? (double)_lastDeckPosMs / durMs : startRatio;
                    double iR = durMs > 0 ? (double)slot.IntroEndMs / durMs : 0.0;
                    ui.Waveform.SetState(pR, startRatio, _lastActiveSlot == slotIndex, _lastActiveSlot == slotIndex && _lastDeckPaused,
                        _pflActiveSlot == slotIndex && _lastActiveSlot != slotIndex, iR, endRatio);
                }
            }
            if (_lastActiveSlot == slotIndex)
            {
                if (!TransportWaveform.IsTrimDragging)
                {
                    double pR = durMs > 0 ? (double)_lastDeckPosMs / durMs : startRatio;
                    double iR = durMs > 0 ? (double)slot.IntroEndMs / durMs : 0.0;
                    TransportWaveform.SetState(pR, startRatio, true, _lastDeckPaused, false, iR, endRatio);
                }
                int effPosMs = Math.Max(0, Math.Min(effDurMs, _lastDeckPosMs - newStartMs));
                TxtNowTime.Text = string.Format("{0} / {1}", FormatMs(effPosMs), FormatMs(effDurMs));
                if (TxtNowRemaining != null)
                {
                    TxtNowRemaining.Text = string.Format("剩余 {0}", FormatMs(Math.Max(0, newEndMs - _lastDeckPosMs)));
                }
            }
            TxtFooterStatus.Text = string.Format("正在无损裁剪 [{0:00}]：{1} → {2}（有效时长 {3}，松手立即生效）",
                slotIndex + 1, FormatMs(newStartMs), FormatMs(newEndMs), FormatMs(effDurMs));
        }

        private void ApplySlotTrim(int slotIndex, double startRatio, double endRatio)
        {
            _liveTrimPreviewSlot = -1;
            if (slotIndex < 0 || slotIndex >= _settings.SongSlots.Count) return;
            var slot = _settings.SongSlots[slotIndex];
            int durMs = GetSlotDurationMs(slotIndex);
            if (durMs <= 0)
            {
                int probed = AudioEngineNative.MMM_ProbeAudioDurationMs(slot.FilePath);
                if (probed > 0)
                {
                    slot.DurationMs = probed;
                    durMs = probed;
                }
            }
            if (durMs <= 0) return;

            int newStartMs = startRatio <= 0.008 ? 0 : Math.Max(0, (int)Math.Round(startRatio * durMs));
            int newEndMs = endRatio >= 0.992 ? 0 : Math.Min(durMs - 100, (int)Math.Round(endRatio * durMs));
            if (newEndMs > 0 && newEndMs < newStartMs + 1000)
            {
                if (newStartMs + 1000 < durMs - 100) newEndMs = newStartMs + 1000;
                else newEndMs = 0;
            }
            if (newStartMs >= durMs - 1000) newStartMs = Math.Max(0, durMs - 1000);

            slot.StartPositionMs = newStartMs;
            slot.EndPositionMs = newEndMs;
            _settings.RememberCuePoint(slot.FilePath, newStartMs);
            _settings.RememberTrimEndPoint(slot.FilePath, newEndMs);
            SaveSettings();

            if (_lastActiveSlot == slotIndex)
            {
                AudioEngineNative.MMM_DeckSetTrimRange(newStartMs, newEndMs);
                if (newStartMs > 0 && _lastDeckPosMs < newStartMs)
                {
                    AudioEngineNative.MMM_DeckSeek(newStartMs);
                    _lastDeckPosMs = newStartMs;
                }
                else if (newEndMs > 0 && _lastDeckPosMs > newEndMs)
                {
                    AudioEngineNative.MMM_DeckSeek(Math.Max(newStartMs, newEndMs - 300));
                    _lastDeckPosMs = Math.Max(newStartMs, newEndMs - 300);
                }
            }

            RefreshSlotCueUi(slotIndex);
            int effEnd = GetEffectiveEndMs(slot, durMs);
            int effDur = GetEffectiveDurationMs(slot, durMs);
            if (newStartMs == 0 && newEndMs == 0)
            {
                TxtFooterStatus.Text = string.Format("已恢复 [{0:00}] {1} 完整时长（00:00 → {2}）",
                    slotIndex + 1, slot.DisplayName, FormatMs(durMs));
            }
            else
            {
                TxtFooterStatus.Text = string.Format("已无损裁剪 [{0:00}] {1}：{2} → {3}（有效时长 {4}，未改动原文件）",
                    slotIndex + 1, slot.DisplayName, FormatMs(newStartMs), FormatMs(effEnd), FormatMs(effDur));
            }
        }

        private void LoadAllWaveformsAsync()
        {
            if (_settings == null || _settings.SongSlots == null) return;
            for (int i = 0; i < _settings.SongSlots.Count; i++)
            {
                LoadSlotWaveformAsync(i);
            }
        }

        private void AnalyzeAllLoudnessAsync()
        {
            if (_settings == null || _settings.SongSlots == null) return;
            for (int i = 0; i < _settings.SongSlots.Count; i++)
            {
                AnalyzeSlotLoudnessAsync(i);
            }
        }

        private async void AnalyzeSlotLoudnessAsync(int slotIndex)
        {
            if (_settings == null || slotIndex < 0 || slotIndex >= _settings.SongSlots.Count) return;
            var slot = _settings.SongSlots[slotIndex];
            string path = slot.FilePath;
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;

            long curSize = 0;
            try { curSize = new FileInfo(path).Length; } catch { }
            if (curSize > 0 && slot.LoudnessFileSize == curSize && Math.Abs(slot.TrackLufs) > 0.01f && slot.LoudnessGain > 0.1f)
            {
                return; // Already cached!
            }

            await _loudnessSemaphore.WaitAsync();
            try
            {
                float lufs = -14.0f, gainLin = 1.0f, peak = 0.0f;
                bool ok = await Task.Run(() => AudioEngineNative.AnalyzeTrackLoudness(path, out lufs, out gainLin, out peak));
                if (!ok) return;
                if (slotIndex >= _settings.SongSlots.Count) return;
                if (!string.Equals(_settings.SongSlots[slotIndex].FilePath, path, StringComparison.OrdinalIgnoreCase)) return;

                var target = _settings.SongSlots[slotIndex];
                target.TrackLufs = lufs;
                target.LoudnessGain = gainLin;
                target.LoudnessFileSize = curSize;
                _settings.RememberLoudness(path, lufs, gainLin);
                _settings.Save();

                if (_lastActiveSlot == slotIndex && ChkLoudnessNorm != null && ChkLoudnessNorm.IsChecked == true)
                {
                    AudioEngineNative.MMM_DeckSetTrackGain(gainLin);
                }
                if (_pflActiveSlot == slotIndex)
                {
                    AudioEngineNative.MMM_PflSetGain(ComputePflHeadphoneGain(_pflActiveSlot));
                }
            }
            finally
            {
                _loudnessSemaphore.Release();
            }
        }

        private byte[] TryGetCachedWaveform(SongSlotConfig slot)
        {
            if (slot == null || string.IsNullOrEmpty(slot.FilePath) || !File.Exists(slot.FilePath)) return null;
            if (string.IsNullOrEmpty(slot.WaveformB64) || slot.WaveformFileSize <= 0) return null;
            try
            {
                var fi = new FileInfo(slot.FilePath);
                if (fi.Length != slot.WaveformFileSize) return null;
                byte[] bytes = Convert.FromBase64String(slot.WaveformB64);
                return bytes.Length == WaveformPeakCount ? bytes : null;
            }
            catch { return null; }
        }

        private async void LoadSlotWaveformAsync(int slotIndex)
        {
            if (_settings == null || slotIndex < 0 || slotIndex >= _settings.SongSlots.Count) return;
            var slot = _settings.SongSlots[slotIndex];
            string path = slot.FilePath;
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                _waveformCache.Remove(slotIndex);
                if (slotIndex < _padUis.Count && _padUis[slotIndex].Waveform != null)
                    _padUis[slotIndex].Waveform.Peaks = null;
                return;
            }

            byte[] cached = TryGetCachedWaveform(slot);
            if (cached != null)
            {
                _waveformCache[slotIndex] = cached;
                if (slotIndex < _padUis.Count && _padUis[slotIndex].Waveform != null)
                    _padUis[slotIndex].Waveform.Peaks = cached;
                if (_lastActiveSlot == slotIndex)
                    TransportWaveform.Peaks = cached;
                return;
            }

            await _waveformSemaphore.WaitAsync();
            try
            {
                int durMs = 0;
                long fileLen = 0;
                byte[] peaks = await Task.Run(() =>
                {
                    try { fileLen = new FileInfo(path).Length; } catch { }
                    return AudioEngineNative.ExtractWaveformPeaks(path, WaveformPeakCount, out durMs);
                });

                if (peaks == null || peaks.Length == 0) return;
                if (slotIndex >= _settings.SongSlots.Count) return;
                if (!string.Equals(_settings.SongSlots[slotIndex].FilePath, path, StringComparison.OrdinalIgnoreCase)) return;

                _settings.SongSlots[slotIndex].WaveformB64 = Convert.ToBase64String(peaks);
                _settings.SongSlots[slotIndex].WaveformFileSize = fileLen;
                if (durMs > 0) _settings.SongSlots[slotIndex].DurationMs = durMs;
                _settings.Save();

                _waveformCache[slotIndex] = peaks;
                if (slotIndex < _padUis.Count && _padUis[slotIndex].Waveform != null)
                {
                    _padUis[slotIndex].Waveform.Peaks = peaks;
                    if (durMs > 0) _padUis[slotIndex].TxtTotalTime.Text = FormatMs(durMs);
                }
                if (_lastActiveSlot == slotIndex)
                {
                    TransportWaveform.Peaks = peaks;
                }
            }
            finally
            {
                _waveformSemaphore.Release();
            }
        }

        private static bool IsClickInsideControl(DependencyObject origin, DependencyObject stopAt)
        {
            var cur = origin;
            while (cur != null && cur != stopAt)
            {
                if (cur is System.Windows.Controls.Primitives.ButtonBase) return true;
                var fe = cur as FrameworkElement;
                if (fe != null && fe.Tag as string == "NoPadToggle") return true;
                cur = VisualTreeHelper.GetParent(cur);
            }
            return false;
        }

        private PadUiRefs CreatePadElement(int slotIndex, SongSlotConfig slot, Color accent, bool isLast)
        {
            var refs = new PadUiRefs();
            bool hasFile = !string.IsNullOrEmpty(slot.FilePath) && File.Exists(slot.FilePath);
            SolidColorBrush accentBrush = PadAccentBrushes[slotIndex % PadAccentBrushes.Length];

            var root = new Border
            {
                CornerRadius = new CornerRadius(10),
                Background = BrushPadIdleBg,
                BorderBrush = BrushPadIdleBorder,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(1),
                Margin = new Thickness(0, 0, 0, isLast ? 0 : PadGap),
                Height = _currentPadHeight,
                AllowDrop = true,
                ClipToBounds = true
            };
            refs.RootBorder = root;

            // Drag & Drop handlers on the whole pad
            root.DragOver += (s, e) =>
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop))
                {
                    e.Effects = DragDropEffects.Copy;
                    root.BorderBrush = accentBrush;
                }
                else
                {
                    e.Effects = DragDropEffects.None;
                }
                e.Handled = true;
            };
            root.DragLeave += (s, e) => UpdatePadHighlights(_lastActiveSlot, _lastDeckPaused, _lastDeckPosMs, _lastDeckDurMs);
            root.Drop += (s, e) =>
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop))
                {
                    var files = e.Data.GetData(DataFormats.FileDrop) as string[];
                    if (files != null && files.Length > 0)
                    {
                        AssignFilesStartingAtSlot(slotIndex, files);
                    }
                }
            };

            var stack = new Grid();
            stack.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            stack.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // ============ TOP HALF: Compact Header (Click to Play / Pause / Resume) ============
            var topZone = new Border
            {
                Background = Brushes.Transparent,
                CornerRadius = new CornerRadius(0, 9, 0, 0),
                Padding = new Thickness(10, 5, 10, 4),
                VerticalAlignment = hasFile ? VerticalAlignment.Stretch : VerticalAlignment.Center,
                Cursor = System.Windows.Input.Cursors.Hand
            };
            topZone.MouseLeftButtonDown += (s, e) =>
            {
                _padDragJustCompleted = false;
                if (IsClickInsideControl(e.OriginalSource as DependencyObject, topZone))
                {
                    _padDragSourceSlot = -1;
                    return;
                }
                _padDragSourceSlot = slotIndex;
                _padDragStartPt = SongPadsHostGrid != null ? e.GetPosition(SongPadsHostGrid) : e.GetPosition(this);
            };
            topZone.MouseLeftButtonUp += (s, e) =>
            {
                if (_isPadDragging || _padDragJustCompleted)
                {
                    _padDragJustCompleted = false;
                    return;
                }
                _padDragSourceSlot = -1;
                if (IsClickInsideControl(e.OriginalSource as DependencyObject, topZone)) return;
                TriggerSlot(slotIndex, forceRestart: false);
            };
            refs.TopClickZone = topZone;

            var contentGrid = new Grid();
            contentGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            contentGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            contentGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // Left badges: Slot number + Hotkey pill
            var badgeStack = new StackPanel
            {
                Orientation = System.Windows.Controls.Orientation.Vertical,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0),
                Width = 72
            };
            var indexGlow = new Border
            {
                CornerRadius = new CornerRadius(5),
                Background = accentBrush,
                Opacity = 0.0,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
                Effect = new System.Windows.Media.Effects.DropShadowEffect
                {
                    BlurRadius = 9,
                    ShadowDepth = 0,
                    Color = accent,
                    Opacity = 0.72,
                    RenderingBias = System.Windows.Media.Effects.RenderingBias.Performance
                }
            };
            var indexBadge = new Border
            {
                CornerRadius = new CornerRadius(5),
                Background = hasFile ? BrushSlotIdleBadgeBg : FreezeBrush(Color.FromRgb(226, 232, 240)),
                BorderBrush = hasFile ? BrushSlotIdleBadgeBorder : FreezeBrush(Color.FromRgb(203, 213, 225)),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(0, 1, 0, 1)
            };
            var txtIdx = new TextBlock
            {
                Text = (slotIndex + 1).ToString("00"),
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                Foreground = hasFile ? BrushSlotIdleBadgeText : BrushTextIdle,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center
            };
            indexBadge.Child = txtIdx;
            var indexHost = new Grid { Margin = new Thickness(0, 0, 0, 3) };
            indexHost.Children.Add(indexGlow);
            indexHost.Children.Add(indexBadge);
            refs.IndexBadgeGlow = indexGlow;
            refs.IndexBadge = indexBadge;
            refs.TxtIndex = txtIdx;

            var keyBadge = new Border
            {
                Tag = "NoPadToggle",
                CornerRadius = new CornerRadius(4),
                Background = BrushKeyCapBg,
                BorderBrush = BrushKeyCapBorder,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(3, 1, 3, 1),
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = BuildHotkeyBindingTooltip(
                    string.Format("槽位 {0:00}", slotIndex + 1), slot.HotkeyVk, slot.HotkeyDeviceId, slot.HotkeyDeviceLabel,
                    "点击自定义此槽位的全局快捷键（按目标键盘/鼠标即可绑定该设备专属 ID）")
            };
            var txtKey = new TextBlock
            {
                Text = slot.HotkeyVk != 0 ? GlobalHotkeyManager.FormatKeyBadgeLabel(slot.HotkeyModifiers, slot.HotkeyVk, slot.HotkeyDeviceLabel) : "未设置",
                FontSize = !string.IsNullOrEmpty(slot.HotkeyDeviceLabel) ? 9.8 : 10.5,
                Foreground = BrushKeyCapText,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            keyBadge.Child = txtKey;
            keyBadge.MouseLeftButtonUp += (s, e) =>
            {
                e.Handled = true;
                BeginHotkeyCapture(slotIndex);
            };
            refs.KeyBadge = keyBadge;
            refs.TxtKey = txtKey;

            badgeStack.Children.Add(indexHost);
            badgeStack.Children.Add(keyBadge);
            Grid.SetColumn(badgeStack, 0);
            contentGrid.Children.Add(badgeStack);

            // Middle: Slightly smaller song title & status / cue badge
            var textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
            var txtTitle = new TextBlock
            {
                Text = hasFile ? slot.DisplayName : "空槽位 — 点击「选歌」或直接拖入音频",
                FontSize = 13,
                FontWeight = hasFile ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = hasFile ? BrushTextLight : BrushTextMuted,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            var subRow = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 0) };
            var txtState = new TextBlock
            {
                Text = hasFile ? "就绪 · 点击上半区播放/暂停 · 拖动可排序" : "支持 MP3 / WAV / FLAC / M4A / AAC",
                FontSize = 11,
                Foreground = BrushTextIdle,
                VerticalAlignment = VerticalAlignment.Center
            };
            var txtSub = new TextBlock
            {
                Text = hasFile ? ("  ·  " + Path.GetExtension(slot.FilePath).TrimStart('.').ToUpperInvariant()) : "",
                FontSize = 11,
                Foreground = BrushTextMuted,
                VerticalAlignment = VerticalAlignment.Center
            };

            var cueBadge = new Border
            {
                Tag = "NoPadToggle",
                CornerRadius = new CornerRadius(4),
                Background = FreezeBrush(Color.FromRgb(224, 242, 254)),
                BorderBrush = FreezeBrush(Color.FromRgb(2, 132, 199)),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(5, 0.5, 5, 0.5),
                Margin = new Thickness(7, 0, 0, 0),
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = "点击清除自定义起点，恢复从 00:00 播放",
                Visibility = (hasFile && slot.StartPositionMs > 0) ? Visibility.Visible : Visibility.Collapsed
            };
            var txtCueBadge = new TextBlock
            {
                Text = string.Format("起点 {0} ×", FormatMs(slot.StartPositionMs)),
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = BrushTextCue
            };
            cueBadge.Child = txtCueBadge;
            cueBadge.MouseLeftButtonUp += (s, e) =>
            {
                e.Handled = true;
                ClearSlotCuePoint(slotIndex);
            };
            refs.CueBadge = cueBadge;
            refs.TxtCueBadge = txtCueBadge;

            var introBadge = new Border
            {
                Tag = "NoPadToggle",
                CornerRadius = new CornerRadius(4),
                Background = FreezeBrush(Color.FromRgb(254, 243, 199)),
                BorderBrush = FreezeBrush(Color.FromRgb(217, 119, 6)),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(5, 0.5, 5, 0.5),
                Margin = new Thickness(6, 0, 0, 0),
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = "点击清除前奏/高潮标记点",
                Visibility = (hasFile && slot.IntroEndMs > 0) ? Visibility.Visible : Visibility.Collapsed
            };
            var txtIntroBadge = new TextBlock
            {
                Text = string.Format("高潮 {0} ×", FormatMs(slot.IntroEndMs)),
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = FreezeBrush(Color.FromRgb(180, 83, 9))
            };
            introBadge.Child = txtIntroBadge;
            introBadge.MouseLeftButtonUp += (s, e) =>
            {
                e.Handled = true;
                ClearSlotIntroPoint(slotIndex);
            };
            refs.IntroBadge = introBadge;
            refs.TxtIntroBadge = txtIntroBadge;

            var titleRow = new Grid();
            titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var liveStatusBadge = new Border
            {
                CornerRadius = new CornerRadius(4),
                Background = BrushPadActivePlayBorder,
                Padding = new Thickness(6, 1.5, 6, 1.5),
                Margin = new Thickness(0, 0, 7, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = Visibility.Collapsed
            };
            var liveBadgeStack = new StackPanel
            {
                Orientation = System.Windows.Controls.Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            var liveStatusDot = new System.Windows.Shapes.Ellipse
            {
                Width = 6,
                Height = 6,
                Fill = Brushes.White,
                Margin = new Thickness(0, 0, 4, 0),
                VerticalAlignment = VerticalAlignment.Center,
                SnapsToDevicePixels = false,
                UseLayoutRounding = false
            };
            var txtLiveStatusBadge = new TextBlock
            {
                Text = "播放中",
                FontSize = 10.5,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                VerticalAlignment = VerticalAlignment.Center
            };
            liveBadgeStack.Children.Add(liveStatusDot);
            liveBadgeStack.Children.Add(txtLiveStatusBadge);
            liveStatusBadge.Child = liveBadgeStack;
            Grid.SetColumn(liveStatusBadge, 0);
            titleRow.Children.Add(liveStatusBadge);
            refs.LiveStatusBadge = liveStatusBadge;
            refs.LiveStatusDot = liveStatusDot;
            refs.TxtLiveStatusBadge = txtLiveStatusBadge;

            txtTitle.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(txtTitle, 1);
            titleRow.Children.Add(txtTitle);

            subRow.Children.Add(txtState);
            subRow.Children.Add(txtSub);
            subRow.Children.Add(cueBadge);
            subRow.Children.Add(introBadge);
            textStack.Children.Add(titleRow);
            textStack.Children.Add(subRow);
            refs.TxtTitle = txtTitle;
            refs.TxtPlayState = txtState;
            refs.TxtSubtitle = txtSub;
            Grid.SetColumn(textStack, 1);
            contentGrid.Children.Add(textStack);

            // Right: Tactile hardware vector-icon buttons (排队, headphones 预听, ⇄ 换歌, red ✕)
            var btnStack = new StackPanel
            {
                Orientation = System.Windows.Controls.Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };

            var txtQueue = new TextBlock
            {
                Text = "排队",
                FontSize = 11,
                FontWeight = FontWeights.Medium,
                Foreground = BrushTextLight,
                VerticalAlignment = VerticalAlignment.Center
            };
            var btnQueue = new System.Windows.Controls.Button
            {
                Content = txtQueue,
                Style = (Style)FindResource("TactileGrayButton"),
                Padding = new Thickness(7, 3, 7, 3),
                Margin = new Thickness(0, 0, 5, 0),
                ToolTip = "左键加入/移出待播队列（加歌后自动亮起右上角「队列连播」）；右键可插队到下一首",
                Visibility = hasFile ? Visibility.Visible : Visibility.Collapsed
            };
            btnQueue.Click += (s, e) => ToggleSlotInPlayQueue(slotIndex);
            var qMenu = new System.Windows.Controls.ContextMenu();
            qMenu.Opened += (s, e) =>
            {
                qMenu.Items.Clear();
                bool hasSlotFile = slotIndex >= 0 && slotIndex < _settings.SongSlots.Count &&
                                   !string.IsNullOrEmpty(_settings.SongSlots[slotIndex].FilePath) &&
                                   File.Exists(_settings.SongSlots[slotIndex].FilePath);
                int qPos = FindSlotInPlayQueue(slotIndex);
                if (hasSlotFile)
                {
                    var miNext = new System.Windows.Controls.MenuItem { Header = "插队到下一首播放" };
                    miNext.Click += (s2, e2) => EnqueueSlotToPlayQueue(slotIndex, insertFront: true);
                    qMenu.Items.Add(miNext);

                    var miTail = new System.Windows.Controls.MenuItem { Header = "加入待播队列尾部" };
                    miTail.Click += (s2, e2) => EnqueueSlotToPlayQueue(slotIndex, insertFront: false);
                    qMenu.Items.Add(miTail);

                    if (qPos >= 0)
                    {
                        var miRm = new System.Windows.Controls.MenuItem { Header = string.Format("移出待播队列（当前排第 {0}）", qPos + 1) };
                        miRm.Click += (s2, e2) => RemoveSlotFromPlayQueue(slotIndex, announce: true);
                        qMenu.Items.Add(miRm);
                    }
                    qMenu.Items.Add(new Separator());
                }
                var miOpen = new System.Windows.Controls.MenuItem { Header = string.Format("打开待播队列管理（当前 {0} 首）...", _playQueue.Count) };
                miOpen.Click += (s2, e2) => OpenPlayQueuePopup();
                qMenu.Items.Add(miOpen);
            };
            btnQueue.ContextMenu = qMenu;
            topZone.ContextMenu = qMenu;
            refs.BtnQueue = btnQueue;
            refs.TxtQueue = txtQueue;

            System.Windows.Shapes.Path pflArch, pflCups;
            var pflIcon = CreateHeadphoneIcon(BrushIconDark, out pflArch, out pflCups);
            pflIcon.Margin = new Thickness(0, 0, 4, 0);
            var txtPfl = new TextBlock
            {
                Text = "预听",
                FontSize = 11.5,
                FontWeight = FontWeights.Medium,
                Foreground = BrushTextLight,
                VerticalAlignment = VerticalAlignment.Center
            };
            var pflRow = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            pflRow.Children.Add(pflIcon);
            pflRow.Children.Add(txtPfl);

            var btnPfl = new System.Windows.Controls.Button
            {
                Content = pflRow,
                Style = (Style)FindResource("TactileGrayButton"),
                Padding = new Thickness(8, 3, 8, 3),
                Margin = new Thickness(0, 0, 5, 0),
                ToolTip = "仅在本地监听耳机中预听此歌曲（绝不输出给观众；预听时自动屏蔽耳机里正在播的直播音乐，取消预听自动恢复）",
                Visibility = hasFile ? Visibility.Visible : Visibility.Collapsed
            };
            btnPfl.Click += (s, e) => ToggleSlotPfl(slotIndex);
            refs.BtnPfl = btnPfl;
            refs.TxtPfl = txtPfl;
            refs.IconPflArch = pflArch;
            refs.IconPflCups = pflCups;

            var swapIcon = CreateSwapArrowsIcon(BrushIconDark);
            swapIcon.Margin = new Thickness(0, 0, 4, 0);
            var txtPick = new TextBlock
            {
                Text = hasFile ? "换歌" : "选歌",
                FontSize = 11.5,
                FontWeight = FontWeights.Medium,
                Foreground = BrushTextLight,
                VerticalAlignment = VerticalAlignment.Center
            };
            var pickRow = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            pickRow.Children.Add(swapIcon);
            pickRow.Children.Add(txtPick);

            var btnPick = new System.Windows.Controls.Button
            {
                Content = pickRow,
                Style = (Style)FindResource("TactileGrayButton"),
                Padding = new Thickness(8, 3, 9, 3),
                Margin = new Thickness(0, 0, 5, 0),
                ToolTip = hasFile ? "更换此槽位的歌曲（支持多选批量填充）" : "选择音频文件载入此槽位（支持多选批量填充）"
            };
            btnPick.Click += (s, e) => PickFileForSlot(slotIndex);

            var btnClear = new System.Windows.Controls.Button
            {
                Content = CreateCloseCrossIcon(hasFile ? BrushIconDanger : BrushTextMuted),
                Style = (Style)FindResource("TactileGrayButton"),
                Padding = new Thickness(7, 4, 7, 4),
                ToolTip = hasFile
                    ? "清空此槽位歌曲（保留槽位编号；若为末尾槽位则自动移除）"
                    : "删除此空槽位（后面槽位自动前移）",
                IsEnabled = hasFile || _settings.SongSlots.Count > 1
            };
            btnClear.Click += (s, e) => ClearSlot(slotIndex);

            btnStack.Children.Add(btnQueue);
            btnStack.Children.Add(btnPfl);
            btnStack.Children.Add(btnPick);
            btnStack.Children.Add(btnClear);
            Grid.SetColumn(btnStack, 2);
            contentGrid.Children.Add(btnStack);

            topZone.Child = contentGrid;
            Grid.SetRow(topZone, 0);
            stack.Children.Add(topZone);

            // ============ BOTTOM HALF: Ceramic Card + Inset Dark OLED Waveform Capsule + Light 3D Buttons ============
            var bottomZone = new Border
            {
                Background = Brushes.Transparent,
                Padding = new Thickness(10, 0, 10, 6),
                Visibility = hasFile ? Visibility.Visible : Visibility.Collapsed
            };
            bottomZone.MouseLeftButtonUp += (s, e) =>
            {
                if (!IsClickInsideControl(e.OriginalSource as DependencyObject, bottomZone)) e.Handled = true;
            };
            refs.BottomSeekBarZone = bottomZone;

            var bottomRowGrid = new Grid();
            bottomRowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Dark OLED waveform capsule
            bottomRowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Crisp light tactile cue buttons

            var oledCapsule = new Border
            {
                Background = BrushOledCapsuleIdleBg,
                BorderBrush = BrushOledBorderIdle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(8, 2, 8, 2),
                VerticalAlignment = VerticalAlignment.Center
            };
            refs.OledCapsule = oledCapsule;

            var seekGrid = new Grid();
            seekGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(38) }); // Current time
            seekGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Waveform bar
            seekGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(42) }); // Total time

            var txtCurTime = new TextBlock
            {
                Text = FormatMs(slot.StartPositionMs),
                Style = (Style)FindResource("MonoNumText"),
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = slot.StartPositionMs > 0 ? BrushPadTimeCue : BrushPadTimeIdle,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(txtCurTime, 0);
            seekGrid.Children.Add(txtCurTime);
            refs.TxtCurTime = txtCurTime;

            byte[] initPeaks = null;
            if (!_waveformCache.TryGetValue(slotIndex, out initPeaks))
            {
                initPeaks = TryGetCachedWaveform(slot);
                if (initPeaks != null) _waveformCache[slotIndex] = initPeaks;
            }

            var waveform = new WaveformBar
            {
                Height = 22,
                IsLightTheme = true,
                Margin = new Thickness(4, 0, 4, 0),
                Peaks = initPeaks,
                ToolTip = "拖动中间跳转进度；拖动左/右边缘可无损裁剪歌曲起点与结尾（拖回边界恢复完整时长）"
            };
            waveform.SeekPreview += ratio =>
            {
                int durMs = GetSlotDurationMs(slotIndex);
                if (durMs <= 0) return;
                int previewMs = (int)Math.Round(ratio * durMs);
                txtCurTime.Text = FormatMs(previewMs);
            };
            waveform.SeekCommitted += ratio =>
            {
                int durMs = GetSlotDurationMs(slotIndex);
                if (durMs <= 0)
                {
                    int probed = AudioEngineNative.MMM_ProbeAudioDurationMs(_settings.SongSlots[slotIndex].FilePath);
                    if (probed > 0)
                    {
                        _settings.SongSlots[slotIndex].DurationMs = probed;
                        durMs = probed;
                        refs.TxtTotalTime.Text = FormatMs(GetEffectiveDurationMs(_settings.SongSlots[slotIndex], probed));
                    }
                }
                if (durMs <= 0) return;
                int effEndMs = GetEffectiveEndMs(_settings.SongSlots[slotIndex], durMs);
                int targetMs = Math.Max(Math.Max(0, _settings.SongSlots[slotIndex].StartPositionMs),
                    Math.Min(effEndMs > 100 ? effEndMs - 50 : effEndMs, (int)Math.Round(ratio * durMs)));

                if (_pflActiveSlot == slotIndex)
                {
                    AudioEngineNative.MMM_PflSeek(targetMs);
                    _lastPflPosMs = targetMs;
                    RefreshSinglePadSeekVisual(slotIndex);
                    TxtFooterStatus.Text = string.Format("耳机预听已拖动到 [{0:00}] {1}（仅自己听，未输出给观众）", slotIndex + 1, FormatMs(targetMs));
                }
                else if (_lastActiveSlot == slotIndex)
                {
                    AudioEngineNative.MMM_DeckSeek(targetMs);
                    _lastDeckPosMs = targetMs;
                    RefreshSinglePadSeekVisual(slotIndex);
                    TxtFooterStatus.Text = string.Format("已跳转到 [{0:00}] {1}", slotIndex + 1, FormatMs(targetMs));
                }
                else
                {
                    PlaySlotFromPosition(slotIndex, targetMs);
                }
            };
            waveform.TrimPreview += (sR, eR) => PreviewSlotTrim(slotIndex, sR, eR);
            waveform.TrimCommitted += (sR, eR) => ApplySlotTrim(slotIndex, sR, eR);
            Grid.SetColumn(waveform, 1);
            seekGrid.Children.Add(waveform);
            refs.Waveform = waveform;

            int initEffDurMs = GetEffectiveDurationMs(slot, slot.DurationMs);
            bool initIsTrimmed = slot.StartPositionMs > 0 || (slot.EndPositionMs > 0 && slot.EndPositionMs < slot.DurationMs - 50);
            var txtTotalTime = new TextBlock
            {
                Text = FormatMs(initEffDurMs),
                Style = (Style)FindResource("MonoNumText"),
                FontSize = 11,
                Foreground = initIsTrimmed ? BrushPadTimePlay : BrushPadTimeIdle,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(txtTotalTime, 2);
            seekGrid.Children.Add(txtTotalTime);
            refs.TxtTotalTime = txtTotalTime;

            oledCapsule.Child = seekGrid;
            Grid.SetColumn(oledCapsule, 0);
            bottomRowGrid.Children.Add(oledCapsule);

            var cueBtnStack = new StackPanel
            {
                Orientation = System.Windows.Controls.Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 0, 0)
            };
            var btnMarkCue = new System.Windows.Controls.Button
            {
                Content = slot.IntroEndMs > 0 ? "取消标点" : "标点",
                Style = (Style)FindResource("TactileGrayButton"),
                Padding = new Thickness(7, 4, 7, 4),
                FontSize = 11,
                Margin = new Thickness(0, 0, 5, 0),
                FontWeight = slot.IntroEndMs > 0 ? FontWeights.SemiBold : FontWeights.Medium,
                ToolTip = "左键一键标记/取消前奏高潮点（橙色标记 + 倒计时提醒）；右键重设当前位置或微调"
            };
            if (slot.IntroEndMs > 0)
            {
                btnMarkCue.Background = BrushIntroActiveBg;
                btnMarkCue.BorderBrush = BrushIntroActiveBorder;
                btnMarkCue.Foreground = BrushIntroActiveText;
            }
            btnMarkCue.Click += (s, e) => ToggleOrSetSlotIntroPoint(slotIndex);
            btnMarkCue.ContextMenu = BuildIntroMarkerContextMenu(slotIndex);
            refs.BtnMarkCue = btnMarkCue;

            var btnSetCue = new System.Windows.Controls.Button
            {
                Content = "设起点",
                Style = (Style)FindResource("TactileGrayButton"),
                Padding = new Thickness(9, 4, 9, 4),
                FontSize = 11,
                FontWeight = slot.StartPositionMs > 0 ? FontWeights.SemiBold : FontWeights.Medium,
                ToolTip = "把当前进度设为这首歌的默认起点（蓝色标记，支持在播放中或耳机预听中直接定位）"
            };
            if (slot.StartPositionMs > 0)
            {
                btnSetCue.Background = BrushCueActiveBg;
                btnSetCue.BorderBrush = BrushCueActiveBorder;
                btnSetCue.Foreground = BrushCueActiveText;
            }
            btnSetCue.Click += (s, e) => SetSlotCuePointFromCurrent(slotIndex);
            cueBtnStack.Children.Add(btnMarkCue);
            cueBtnStack.Children.Add(btnSetCue);
            Grid.SetColumn(cueBtnStack, 1);
            bottomRowGrid.Children.Add(cueBtnStack);
            refs.BtnSetCue = btnSetCue;

            bottomZone.Child = bottomRowGrid;
            Grid.SetRow(bottomZone, 1);
            stack.Children.Add(bottomZone);

            var cardShell = new Grid();
            var accentStripCol = new ColumnDefinition { Width = new GridLength(0) };
            cardShell.ColumnDefinitions.Add(accentStripCol);
            cardShell.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            refs.AccentStripCol = accentStripCol;

            var accentStrip = new Border
            {
                Background = Brushes.Transparent,
                CornerRadius = new CornerRadius(9, 0, 0, 9),
                Visibility = Visibility.Collapsed
            };
            refs.AccentStrip = accentStrip;
            Grid.SetColumn(accentStrip, 0);
            cardShell.Children.Add(accentStrip);

            Grid.SetColumn(stack, 1);
            cardShell.Children.Add(stack);

            var topGlassRim = new Border
            {
                Height = 1,
                Margin = new Thickness(6, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Top,
                Background = BrushTopGlassRim,
                IsHitTestVisible = false,
                Visibility = Visibility.Collapsed
            };
            refs.TopGlassRim = topGlassRim;

            var cardHost = new Grid();
            cardHost.Children.Add(cardShell);
            cardHost.Children.Add(topGlassRim);

            root.Child = cardHost;
            return refs;
        }

        private int GetSlotDurationMs(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= _settings.SongSlots.Count) return 0;
            if (_lastActiveSlot == slotIndex && _lastDeckDurMs > 0) return _lastDeckDurMs;
            return _settings.SongSlots[slotIndex].DurationMs;
        }

        private void RefreshSinglePadSeekVisual(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= _padUis.Count || slotIndex >= _settings.SongSlots.Count) return;
            var ui = _padUis[slotIndex];
            var slot = _settings.SongSlots[slotIndex];
            int durMs = GetSlotDurationMs(slotIndex);
            bool isActive = (_lastActiveSlot == slotIndex);
            bool isPfl = (_pflActiveSlot == slotIndex && !isActive);
            int posMs = isActive ? _lastDeckPosMs : (isPfl ? _lastPflPosMs : slot.StartPositionMs);
            double pRatio = durMs > 0 ? (double)posMs / durMs : 0.0;
            double cRatio = durMs > 0 ? (double)slot.StartPositionMs / durMs : 0.0;
            double iRatio = durMs > 0 ? (double)slot.IntroEndMs / durMs : 0.0;
            double eRatio = GetTrimEndRatio(slot, durMs);
            ui.Waveform.SetState(pRatio, cRatio, isActive, isActive && _lastDeckPaused, isPfl, iRatio, eRatio);
            bool isTrimmed = slot.StartPositionMs > 0 || (slot.EndPositionMs > 0 && durMs > 0 && slot.EndPositionMs < durMs - 50);
            if (!ui.Waveform.IsDragging && !ui.Waveform.IsTrimDragging)
            {
                ui.TxtCurTime.Text = FormatMs(posMs);
                if (isPfl) ui.TxtCurTime.Foreground = BrushPadTimePfl;
                ui.TxtTotalTime.Text = FormatMs(GetEffectiveDurationMs(slot, durMs));
                ui.TxtTotalTime.Foreground = isTrimmed ? BrushPadTimePlay : BrushPadTimeIdle;
            }
        }

        private void SetSlotCuePointFromCurrent(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= _settings.SongSlots.Count) return;
            var slot = _settings.SongSlots[slotIndex];
            if (string.IsNullOrEmpty(slot.FilePath) || !File.Exists(slot.FilePath)) return;

            int cueMs;
            if (_pflActiveSlot == slotIndex)
            {
                cueMs = Math.Max(0, _lastPflPosMs);
            }
            else if (_lastActiveSlot == slotIndex)
            {
                cueMs = Math.Max(0, _lastDeckPosMs);
            }
            else
            {
                TxtFooterStatus.Text = "提示：请先播放或开启耳机预听并拖动进度条到想要的位置，再点「设起点」";
                return;
            }

            slot.StartPositionMs = cueMs;
            _settings.RememberCuePoint(slot.FilePath, cueMs);
            SaveSettings();
            if (_lastActiveSlot == slotIndex)
            {
                AudioEngineNative.MMM_DeckSetTrimRange(slot.StartPositionMs, slot.EndPositionMs);
            }
            RefreshSlotCueUi(slotIndex);

            if (cueMs > 0)
            {
                string t = FormatMs(cueMs);
                TxtFooterStatus.Text = string.Format("已设槽位 {0:00} 起点为 {1} — 以后切到此歌将直接从 {1} 播放", slotIndex + 1, t);
                ShowToast(string.Format("已设起点：{0}", t),
                    string.Format("以后每次切到 [{0:00}] {1} 将直接从 {2} 开播", slotIndex + 1, slot.DisplayName, t), true);
            }
            else
            {
                TxtFooterStatus.Text = string.Format("已将槽位 {0:00} 起点重置为 00:00", slotIndex + 1);
            }
        }

        private void ClearSlotCuePoint(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= _settings.SongSlots.Count) return;
            var slot = _settings.SongSlots[slotIndex];
            slot.StartPositionMs = 0;
            _settings.RememberCuePoint(slot.FilePath, 0);
            SaveSettings();
            if (_lastActiveSlot == slotIndex)
            {
                AudioEngineNative.MMM_DeckSetTrimRange(0, slot.EndPositionMs);
            }
            RefreshSlotCueUi(slotIndex);
            TxtFooterStatus.Text = string.Format("已清除槽位 {0:00} 的自定义起点（同步清除记忆），恢复从 00:00 播放", slotIndex + 1);
        }

        private void RefreshSlotCueUi(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= _padUis.Count || slotIndex >= _settings.SongSlots.Count) return;
            var ui = _padUis[slotIndex];
            var slot = _settings.SongSlots[slotIndex];
            if (slot.StartPositionMs > 0)
            {
                ui.TxtCueBadge.Text = string.Format("起点 {0} ×", FormatMs(slot.StartPositionMs));
                ui.CueBadge.Visibility = Visibility.Visible;
            }
            else
            {
                ui.CueBadge.Visibility = Visibility.Collapsed;
            }
            RefreshSinglePadSeekVisual(slotIndex);
            UpdateMarkerButtonVisuals(slotIndex);
            if (_lastActiveSlot == slotIndex)
            {
                int dur = _lastDeckDurMs > 0 ? _lastDeckDurMs : slot.DurationMs;
                TransportWaveform.SetState(
                    dur > 0 ? (double)_lastDeckPosMs / dur : 0.0,
                    dur > 0 ? (double)slot.StartPositionMs / dur : 0.0,
                    true, _lastDeckPaused, false,
                    dur > 0 ? (double)slot.IntroEndMs / dur : 0.0,
                    GetTrimEndRatio(slot, dur));
                if (!TransportWaveform.IsDragging && !TransportWaveform.IsTrimDragging)
                {
                    int effEnd = GetEffectiveEndMs(slot, dur);
                    int effDur = GetEffectiveDurationMs(slot, dur);
                    int effPos = Math.Max(0, Math.Min(effDur, _lastDeckPosMs - Math.Max(0, slot.StartPositionMs)));
                    TxtNowTime.Text = string.Format("{0} / {1}", FormatMs(effPos), FormatMs(effDur));
                    if (TxtNowRemaining != null) TxtNowRemaining.Text = string.Format("剩余 {0}", FormatMs(Math.Max(0, effEnd - _lastDeckPosMs)));
                }
            }
            UpdateBottomMarkerButtons();
        }

        private void RefreshSlotIntroUi(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= _padUis.Count || slotIndex >= _settings.SongSlots.Count) return;
            var ui = _padUis[slotIndex];
            var slot = _settings.SongSlots[slotIndex];
            if (ui.IntroBadge != null && ui.TxtIntroBadge != null)
            {
                if (slot.IntroEndMs > 0)
                {
                    ui.TxtIntroBadge.Text = string.Format("高潮 {0} ×", FormatMs(slot.IntroEndMs));
                    ui.IntroBadge.Visibility = Visibility.Visible;
                }
                else
                {
                    ui.IntroBadge.Visibility = Visibility.Collapsed;
                }
            }
            RefreshSinglePadSeekVisual(slotIndex);
            UpdateMarkerButtonVisuals(slotIndex);
            if (_lastActiveSlot == slotIndex)
            {
                int dur = _lastDeckDurMs > 0 ? _lastDeckDurMs : slot.DurationMs;
                TransportWaveform.SetState(
                    dur > 0 ? (double)_lastDeckPosMs / dur : 0.0,
                    dur > 0 ? (double)slot.StartPositionMs / dur : 0.0,
                    true, _lastDeckPaused, false,
                    dur > 0 ? (double)slot.IntroEndMs / dur : 0.0,
                    GetTrimEndRatio(slot, dur));
                UpdateIntroCountdownUi(slot, _lastDeckPosMs);
            }
            UpdateBottomMarkerButtons();
        }

        private void UpdateMarkerButtonVisuals(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= _padUis.Count || slotIndex >= _settings.SongSlots.Count) return;
            var ui = _padUis[slotIndex];
            var slot = _settings.SongSlots[slotIndex];
            if (ui.BtnSetCue != null)
            {
                bool hasCue = slot.StartPositionMs > 0;
                if (hasCue)
                {
                    ui.BtnSetCue.Background = BrushCueActiveBg;
                    ui.BtnSetCue.BorderBrush = BrushCueActiveBorder;
                    ui.BtnSetCue.Foreground = BrushCueActiveText;
                    ui.BtnSetCue.FontWeight = FontWeights.SemiBold;
                }
                else
                {
                    ui.BtnSetCue.ClearValue(System.Windows.Controls.Control.BackgroundProperty);
                    ui.BtnSetCue.ClearValue(System.Windows.Controls.Control.BorderBrushProperty);
                    ui.BtnSetCue.ClearValue(System.Windows.Controls.Control.ForegroundProperty);
                    ui.BtnSetCue.FontWeight = FontWeights.Medium;
                }
            }
            if (ui.BtnMarkCue != null)
            {
                bool hasIntro = slot.IntroEndMs > 0;
                ui.BtnMarkCue.Content = hasIntro ? "取消标点" : "标点";
                if (hasIntro)
                {
                    ui.BtnMarkCue.Background = BrushIntroActiveBg;
                    ui.BtnMarkCue.BorderBrush = BrushIntroActiveBorder;
                    ui.BtnMarkCue.Foreground = BrushIntroActiveText;
                    ui.BtnMarkCue.FontWeight = FontWeights.SemiBold;
                }
                else
                {
                    ui.BtnMarkCue.ClearValue(System.Windows.Controls.Control.BackgroundProperty);
                    ui.BtnMarkCue.ClearValue(System.Windows.Controls.Control.BorderBrushProperty);
                    ui.BtnMarkCue.ClearValue(System.Windows.Controls.Control.ForegroundProperty);
                    ui.BtnMarkCue.FontWeight = FontWeights.Medium;
                }
            }
        }

        private void UpdateBottomMarkerButtons()
        {
            int target = _lastActiveSlot >= 0 ? _lastActiveSlot : _pflActiveSlot;
            bool hasCue = (target >= 0 && target < _settings.SongSlots.Count && _settings.SongSlots[target].StartPositionMs > 0);
            bool hasIntro = (target >= 0 && target < _settings.SongSlots.Count && _settings.SongSlots[target].IntroEndMs > 0);

            if (BtnSetActiveCue != null)
            {
                if (hasCue)
                {
                    BtnSetActiveCue.Background = BrushCueActiveBg;
                    BtnSetActiveCue.BorderBrush = BrushCueActiveBorder;
                    BtnSetActiveCue.Foreground = BrushCueActiveText;
                    BtnSetActiveCue.FontWeight = FontWeights.SemiBold;
                }
                else
                {
                    BtnSetActiveCue.ClearValue(System.Windows.Controls.Control.BackgroundProperty);
                    BtnSetActiveCue.ClearValue(System.Windows.Controls.Control.BorderBrushProperty);
                    BtnSetActiveCue.ClearValue(System.Windows.Controls.Control.ForegroundProperty);
                    BtnSetActiveCue.FontWeight = FontWeights.Medium;
                }
                if (IconSetActiveCue != null)
                {
                    IconSetActiveCue.Stroke = hasCue ? BrushCueActiveText : BrushCueIdleIcon;
                }
            }
            if (BtnMarkCuePoint != null)
            {
                if (TxtMarkCueLabel != null) TxtMarkCueLabel.Text = hasIntro ? "取消高潮点" : "标前奏/高潮";
                if (IconMarkCue != null)
                {
                    IconMarkCue.Data = Geometry.Parse(hasIntro
                        ? "M 2.5,2.5 L 9.5,9.5 M 9.5,2.5 L 2.5,9.5"
                        : "M 2.5,1.5 H 9.5 V 11 L 6,8.4 L 2.5,11 Z");
                    IconMarkCue.Stroke = hasIntro ? BrushIntroActiveText : BrushIntroIdleIcon;
                }
                if (hasIntro)
                {
                    BtnMarkCuePoint.Background = BrushIntroActiveBg;
                    BtnMarkCuePoint.BorderBrush = BrushIntroActiveBorder;
                    BtnMarkCuePoint.Foreground = BrushIntroActiveText;
                    BtnMarkCuePoint.FontWeight = FontWeights.SemiBold;
                }
                else
                {
                    BtnMarkCuePoint.ClearValue(System.Windows.Controls.Control.BackgroundProperty);
                    BtnMarkCuePoint.ClearValue(System.Windows.Controls.Control.BorderBrushProperty);
                    BtnMarkCuePoint.ClearValue(System.Windows.Controls.Control.ForegroundProperty);
                    BtnMarkCuePoint.FontWeight = FontWeights.Medium;
                }
            }
        }

        private void ToggleOrSetSlotIntroPoint(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= _settings.SongSlots.Count) return;
            var slot = _settings.SongSlots[slotIndex];
            if (slot.IntroEndMs > 0)
            {
                ClearSlotIntroPoint(slotIndex);
            }
            else
            {
                SetSlotIntroPointFromCurrent(slotIndex);
            }
        }

        private void SetSlotIntroPointFromCurrent(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= _settings.SongSlots.Count) return;
            var slot = _settings.SongSlots[slotIndex];
            if (string.IsNullOrEmpty(slot.FilePath) || !File.Exists(slot.FilePath)) return;

            int introMs;
            if (_pflActiveSlot == slotIndex) introMs = Math.Max(0, _lastPflPosMs);
            else if (_lastActiveSlot == slotIndex) introMs = Math.Max(0, _lastDeckPosMs);
            else
            {
                TxtFooterStatus.Text = "提示：请先播放或开启耳机预听并定位到前奏结束/高潮点，再点「标点」";
                return;
            }

            if (introMs < 1000)
            {
                TxtFooterStatus.Text = "提示：前奏/高潮标记点至少需要大于 00:01";
                return;
            }

            slot.IntroEndMs = introMs;
            _settings.RememberIntroPoint(slot.FilePath, introMs);
            SaveSettings();
            RefreshSlotIntroUi(slotIndex);
            string t = FormatMs(introMs);
            TxtFooterStatus.Text = string.Format("🏷 已标前奏/高潮 [{0:00}] {1} = {2}（右键按钮可微调或清除）", slotIndex + 1, slot.DisplayName, t);
            ShowToast(string.Format("已标记前奏/高潮：{0}", t),
                string.Format("播放 [{0:00}] {1} 时将实时倒计时提醒收尾说话", slotIndex + 1, slot.DisplayName), true);
        }

        private void NudgeSlotIntroPoint(int slotIndex, int deltaMs)
        {
            if (slotIndex < 0 || slotIndex >= _settings.SongSlots.Count) return;
            var slot = _settings.SongSlots[slotIndex];
            if (slot.IntroEndMs <= 0)
            {
                TxtFooterStatus.Text = "当前槽位尚未设置前奏/高潮标记，请先左键点击「标点」";
                return;
            }
            int maxMs = slot.DurationMs > 1000 ? slot.DurationMs - 200 : 3600000;
            slot.IntroEndMs = Math.Max(500, Math.Min(maxMs, slot.IntroEndMs + deltaMs));
            _settings.RememberIntroPoint(slot.FilePath, slot.IntroEndMs);
            SaveSettings();
            RefreshSlotIntroUi(slotIndex);
            TxtFooterStatus.Text = string.Format("已微调槽位 [{0:00}] 前奏/高潮点至 {1}", slotIndex + 1, FormatMs(slot.IntroEndMs));
        }

        private void ClearSlotIntroPoint(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= _settings.SongSlots.Count) return;
            var slot = _settings.SongSlots[slotIndex];
            slot.IntroEndMs = 0;
            _settings.RememberIntroPoint(slot.FilePath, 0);
            SaveSettings();
            RefreshSlotIntroUi(slotIndex);
            TxtFooterStatus.Text = string.Format("已清除槽位 [{0:00}] 前奏/高潮标记点", slotIndex + 1);
        }

        private System.Windows.Controls.ContextMenu BuildIntroMarkerContextMenu(int slotIndex)
        {
            var menu = new System.Windows.Controls.ContextMenu();
            var mReset = new System.Windows.Controls.MenuItem { Header = "重设为当前进度" };
            mReset.Click += (s, e) => SetSlotIntroPointFromCurrent(slotIndex);
            var mSub10 = new System.Windows.Controls.MenuItem { Header = "前移 -1.0 秒" };
            mSub10.Click += (s, e) => NudgeSlotIntroPoint(slotIndex, -1000);
            var mSub05 = new System.Windows.Controls.MenuItem { Header = "前移 -0.5 秒" };
            mSub05.Click += (s, e) => NudgeSlotIntroPoint(slotIndex, -500);
            var mAdd05 = new System.Windows.Controls.MenuItem { Header = "后移 +0.5 秒" };
            mAdd05.Click += (s, e) => NudgeSlotIntroPoint(slotIndex, 500);
            var mAdd10 = new System.Windows.Controls.MenuItem { Header = "后移 +1.0 秒" };
            mAdd10.Click += (s, e) => NudgeSlotIntroPoint(slotIndex, 1000);
            var mClear = new System.Windows.Controls.MenuItem { Header = "清除前奏/高潮标记" };
            mClear.Click += (s, e) => ClearSlotIntroPoint(slotIndex);
            menu.Items.Add(mReset);
            menu.Items.Add(new Separator());
            menu.Items.Add(mSub10);
            menu.Items.Add(mSub05);
            menu.Items.Add(mAdd05);
            menu.Items.Add(mAdd10);
            menu.Items.Add(new Separator());
            menu.Items.Add(mClear);
            return menu;
        }

        private void UpdateIntroCountdownUi(SongSlotConfig slot, int posMs)
        {
            if (IntroCountdownBadge == null || TxtIntroCountdown == null) return;
            if (slot == null || slot.IntroEndMs <= 0 || posMs >= slot.IntroEndMs)
            {
                IntroCountdownBadge.Visibility = Visibility.Collapsed;
                return;
            }
            int remainMs = slot.IntroEndMs - posMs;
            int sec = (int)Math.Ceiling(remainMs / 1000.0);
            TxtIntroCountdown.Text = string.Format("距离音乐高潮部分 {0:00}:{1:00}", sec / 60, sec % 60);
            IntroCountdownBadge.Visibility = Visibility.Visible;
            if (remainMs <= 5000)
            {
                bool flashRed = (_blinkTick / 6) % 2 == 0;
                IntroCountdownBadge.Background = flashRed ? BrushIntroRedBg : BrushIntroAmberFlashBg;
                IntroCountdownBadge.BorderBrush = flashRed ? BrushIntroRedBorder : BrushIntroAmberBorder;
                TxtIntroCountdown.Foreground = flashRed ? BrushIntroRedText : BrushIntroAmberFlashText;
            }
            else
            {
                IntroCountdownBadge.Background = BrushIntroNormalBg;
                IntroCountdownBadge.BorderBrush = BrushIntroAmberBorder;
                TxtIntroCountdown.Foreground = BrushIntroNormalText;
            }
        }

        private void PlaySlotFromPosition(int slotIndex, int startMs)
        {
            if (slotIndex < 0 || slotIndex >= _settings.SongSlots.Count) return;
            var slot = _settings.SongSlots[slotIndex];
            if (string.IsNullOrEmpty(slot.FilePath) || !File.Exists(slot.FilePath)) return;

            if (_isMasterMuted)
            {
                TxtFooterStatus.Text = "当前处于「紧急静音」状态，请先取消紧急静音再播放歌曲";
                return;
            }
            if (!_isRunning)
            {
                TxtFooterStatus.Text = "调音台已停止，请先点击左下角「启动调音台」（预听功能仍可独立使用）";
                return;
            }
            if (!_autoSuppressManualCancel && (_autoPhase == AutoBroadcastPhase.AiringTimeSignal || _autoPhase == AutoBroadcastPhase.BreathingGap || _autoPhase == AutoBroadcastPhase.PreparingTimeSignal || _autoPhase == AutoBroadcastPhase.PlayingProgramQueue || _autoActiveFolderPath.Length > 0))
            {
                CancelAutoBroadcastFlow(keepPlayingQueue: false);
            }
            if (!_autoSuppressManualCancel)
            {
                ConsumeSlotIfInPlayQueue(slotIndex);
            }

            int safeStartMs = Math.Max(0, startMs);
            if (slotIndex != _lastActiveSlot)
            {
                int fadeHalfMs = GetSequentialFadeHalfMs();
                if (fadeHalfMs > 0 && HasAudibleOutgoingDeck())
                {
                    BeginSequentialTransition(new PendingDeckTransition
                    {
                        Kind = PendingTransitionKind.Slot,
                        SlotIndex = slotIndex,
                        StartMs = safeStartMs,
                        FadeInMs = fadeHalfMs
                    }, fadeHalfMs, string.Format("[{0:00}] {1}", slotIndex + 1, slot.DisplayName));
                    return;
                }
            }
            else
            {
                ClearPendingTransition();
            }

            PlaySlotImmediateCore(slotIndex, safeStartMs, fadeInMs: 0);
        }

        private void PlaySlotImmediateCore(int slotIndex, int startMs, int fadeInMs)
        {
            if (slotIndex < 0 || slotIndex >= _settings.SongSlots.Count) return;
            var slot = _settings.SongSlots[slotIndex];
            if (string.IsNullOrEmpty(slot.FilePath) || !File.Exists(slot.FilePath)) return;

            if (_isMasterMuted)
            {
                TxtFooterStatus.Text = "当前处于「紧急静音」状态，请先取消紧急静音再播放歌曲";
                return;
            }
            if (!_isRunning)
            {
                TxtFooterStatus.Text = "调音台已停止，请先点击左下角「启动调音台」（预听功能仍可独立使用）";
                return;
            }
            if (GetSelectedMixMode() == MixMode.MicOnly)
            {
                SetMixMode(MixMode.MicAndMusic);
            }

            string err;
            bool loop = GetSelectedDeckPlayMode() == 1;
            int safeStartMs = Math.Max(0, startMs);
            float trackGain = GetEffectiveTrackGain(slot);
            bool started = (fadeInMs >= 100)
                ? AudioEngineNative.DeckPlayFileTrimFadeIn(slotIndex, slot.FilePath, safeStartMs, slot.EndPositionMs, loop, trackGain, fadeInMs, out err)
                : AudioEngineNative.DeckPlayFileTrim(slotIndex, slot.FilePath, safeStartMs, slot.EndPositionMs, loop, trackGain, 0, out err);
            if (!started)
            {
                DarkDialog.Info(this, "LiveDeck 播放错误", "无法播放该歌曲：\n" + err, "知道了", isWarning: true);
                return;
            }

            _playInstanceId++;
            _lastActiveSlot = slotIndex;
            _lastDeckNativeSlot = slotIndex;
            _wasSpecialSlotPlaying = false;
            _queueFileAdvancePending = false;
            _autoFolderAdvancePending = false;
            _autoAdvanceOnEofPending = false;
            _eofNextSlotToPlay = -1;
            _activeQueueFilePath = string.Empty;
            _activeQueueTrackName = string.Empty;
            _activeQueueFileDurMs = 0;
            _lastPlayedSlot = slotIndex;
            _lastDeckPaused = false;
            _lastIsFadingOut = false;
            _lastDeckPosMs = safeStartMs;
            _lastDeckDurMs = slot.DurationMs;
            UpdatePadHighlights(slotIndex, false, _lastDeckPosMs, _lastDeckDurMs);
            UpdateTransportNowPlayingImmediate(slotIndex, false, _lastDeckPosMs, _lastDeckDurMs);
            EnsureSlotVisibleCentered(slotIndex);
            UpdateStopHotkeyLabel();
            UpdateSignalFlowDisplay();
            RecordSongPlayHistory(slotIndex);
            if (fadeInMs >= 100)
            {
                TxtFooterStatus.Text = safeStartMs > 0
                    ? string.Format("正在平滑淡入 [{0:00}] {1}（起点 {2}）", slotIndex + 1, slot.DisplayName, FormatMs(safeStartMs))
                    : string.Format("正在平滑淡入 [{0:00}] {1}（{2:0.0}秒淡入，无混叠）", slotIndex + 1, slot.DisplayName, fadeInMs / 1000.0);
            }
            else
            {
                TxtFooterStatus.Text = safeStartMs > 0
                    ? string.Format("已从 {0} 开始播放 [{1:00}] {2}", FormatMs(safeStartMs), slotIndex + 1, slot.DisplayName)
                    : string.Format("正在播放 [{0:00}] {1}（上一首已自动归零重置）", slotIndex + 1, slot.DisplayName);
            }
        }

        private void UpdatePadKeyLabels()
        {
            for (int i = 0; i < _padUis.Count && i < _settings.SongSlots.Count; i++)
            {
                var ui = _padUis[i];
                var slot = _settings.SongSlots[i];
                if (i == _capturingHotkeySlot)
                {
                    ui.TxtKey.Text = "请按键...";
                    ui.TxtKey.Foreground = BrushKeyCapActiveText;
                    ui.KeyBadge.Background = BrushKeyCapActiveBg;
                    ui.KeyBadge.BorderBrush = BrushPadPauseBorder;
                }
                else
                {
                    ui.TxtKey.Text = slot.HotkeyVk != 0 ? GlobalHotkeyManager.FormatKeyBadgeLabel(slot.HotkeyModifiers, slot.HotkeyVk, slot.HotkeyDeviceLabel) : "未设置";
                    ui.TxtKey.FontSize = !string.IsNullOrEmpty(slot.HotkeyDeviceLabel) ? 9.8 : 10.5;
                    ui.TxtKey.Foreground = slot.HotkeyVk != 0 ? BrushKeyCapText : BrushTextMuted;
                    ui.KeyBadge.Background = BrushKeyCapBg;
                    ui.KeyBadge.BorderBrush = BrushKeyCapBorder;
                    ui.KeyBadge.ToolTip = BuildHotkeyBindingTooltip(
                        string.Format("槽位 {0:00}", i + 1), slot.HotkeyVk, slot.HotkeyDeviceId, slot.HotkeyDeviceLabel,
                        "点击自定义此槽位的全局快捷键（按目标键盘/鼠标即可绑定该设备专属 ID）");
                }
            }
        }

        private void AssignFirstFreeNumpadHotkey(SongSlotConfig slot)
        {
            for (uint vk = 0x61; vk <= 0x69; vk++)
            {
                bool used = _settings.SongSlots.Any(s => s.HotkeyModifiers == 0 && s.HotkeyVk == vk && string.IsNullOrEmpty(s.HotkeyDeviceId))
                            || (_settings.StopHotkeyModifiers == 0 && _settings.StopHotkeyVk == vk && string.IsNullOrEmpty(_settings.StopHotkeyDeviceId))
                            || (_settings.HardStopHotkeyModifiers == 0 && _settings.HardStopHotkeyVk == vk && string.IsNullOrEmpty(_settings.HardStopHotkeyDeviceId))
                            || (_settings.ModeMicOnlyHotkeyModifiers == 0 && _settings.ModeMicOnlyHotkeyVk == vk && string.IsNullOrEmpty(_settings.ModeMicOnlyHotkeyDeviceId))
                            || (_settings.ModeMicMusicHotkeyModifiers == 0 && _settings.ModeMicMusicHotkeyVk == vk && string.IsNullOrEmpty(_settings.ModeMicMusicHotkeyDeviceId))
                            || (_settings.ModeMusicOnlyHotkeyModifiers == 0 && _settings.ModeMusicOnlyHotkeyVk == vk && string.IsNullOrEmpty(_settings.ModeMusicOnlyHotkeyDeviceId))
                            || (_settings.ModeMasterMuteHotkeyModifiers == 0 && _settings.ModeMasterMuteHotkeyVk == vk && string.IsNullOrEmpty(_settings.ModeMasterMuteHotkeyDeviceId));
                if (!used)
                {
                    slot.HotkeyModifiers = 0;
                    slot.HotkeyVk = vk;
                    slot.HotkeyLabel = GlobalHotkeyManager.FormatKeyLabel(0, vk);
                    slot.HotkeyDeviceId = string.Empty;
                    slot.HotkeyDeviceLabel = string.Empty;
                    break;
                }
            }
        }

        private void PickFileForSlot(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= _settings.SongSlots.Count) return;
            var dlg = new OpenFileDialog
            {
                Title = string.Format("为槽位 {0:00} 选择音频文件（支持 Ctrl / Shift / 框选多选）", slotIndex + 1),
                Filter = "音频文件|*.mp3;*.wav;*.flac;*.m4a;*.aac;*.wma;*.ogg;*.mp4|所有文件|*.*",
                Multiselect = true
            };
            if (dlg.ShowDialog(this) == true && dlg.FileNames != null && dlg.FileNames.Length > 0)
            {
                AssignFilesStartingAtSlot(slotIndex, dlg.FileNames);
            }
        }

        private void AssignFilesStartingAtSlot(int slotIndex, IEnumerable<string> filePaths)
        {
            if (slotIndex < 0 || slotIndex >= _settings.SongSlots.Count || filePaths == null) return;

            var validFiles = filePaths
                .Where(f => !string.IsNullOrEmpty(f) && File.Exists(f) && AudioExtensions.Contains(Path.GetExtension(f).ToLowerInvariant()))
                .ToList();
            if (validFiles.Count == 0)
            {
                TxtFooterStatus.Text = "不支持的格式，请选用 MP3 / WAV / FLAC / M4A / AAC 文件";
                return;
            }

            var updatedIndices = new List<int>();
            int skippedForCap = 0;
            int restoredCueCount = 0;
            int singleRestoredCueMs = 0;

            for (int fIdx = 0; fIdx < validFiles.Count; fIdx++)
            {
                string filePath = validFiles[fIdx];
                int targetIdx = -1;

                if (fIdx == 0)
                {
                    targetIdx = slotIndex;
                }
                else
                {
                    // Prefer the earliest empty slot after the target slot, then any earlier empty slot
                    for (int i = slotIndex + 1; i < _settings.SongSlots.Count; i++)
                    {
                        if (string.IsNullOrEmpty(_settings.SongSlots[i].FilePath))
                        {
                            targetIdx = i;
                            break;
                        }
                    }
                    if (targetIdx < 0)
                    {
                        for (int i = 0; i < slotIndex; i++)
                        {
                            if (string.IsNullOrEmpty(_settings.SongSlots[i].FilePath))
                            {
                                targetIdx = i;
                                break;
                            }
                        }
                    }
                    if (targetIdx < 0)
                    {
                        if (_settings.SongSlots.Count < 20)
                        {
                            var newSlot = new SongSlotConfig();
                            AssignFirstFreeNumpadHotkey(newSlot);
                            _settings.SongSlots.Add(newSlot);
                            targetIdx = _settings.SongSlots.Count - 1;
                        }
                        else
                        {
                            skippedForCap = validFiles.Count - fIdx;
                            break;
                        }
                    }
                }

                // Stop playback cleanly if replacing the currently playing/paused slot
                if (_lastActiveSlot == targetIdx)
                {
                    StopDeckPlayback();
                }
                if (_pflActiveSlot == targetIdx)
                {
                    StopPflPlayback();
                }

                var target = _settings.SongSlots[targetIdx];
                if (!string.IsNullOrEmpty(target.FilePath) && target.StartPositionMs > 0)
                {
                    _settings.RememberCuePoint(target.FilePath, target.StartPositionMs);
                }
                int durMs = AudioEngineNative.MMM_ProbeAudioDurationMs(filePath);
                int recalledCue = _settings.RecallCuePoint(filePath, durMs);
                if (recalledCue > 0)
                {
                    restoredCueCount++;
                    singleRestoredCueMs = recalledCue;
                }
                target.FilePath = filePath;
                target.DisplayName = Path.GetFileNameWithoutExtension(filePath);
                target.StartPositionMs = recalledCue;
                target.EndPositionMs = 0;
                target.IntroEndMs = 0;
                target.TrackLufs = 0f;
                target.LoudnessGain = 1.0f;
                target.LoudnessFileSize = 0;
                target.WaveformB64 = string.Empty;
                target.WaveformFileSize = 0;
                target.DurationMs = durMs;
                _settings.RecallTrackMeta(target);
                _waveformCache.Remove(targetIdx);
                SyncPlayQueueSlotReplaced(targetIdx);
                updatedIndices.Add(targetIdx);
            }

            SaveSettings();
            RebuildSongPads();
            RegisterHotkeysIfEnabled();
            foreach (var idx in updatedIndices)
            {
                LoadSlotWaveformAsync(idx);
                AnalyzeSlotLoudnessAsync(idx);
            }

            if (updatedIndices.Count == 1)
            {
                int single = updatedIndices[0];
                if (singleRestoredCueMs > 0)
                {
                    TxtFooterStatus.Text = string.Format("已载入槽位 {0:00}：{1}（已自动恢复记忆起点 {2}）",
                        single + 1, _settings.SongSlots[single].DisplayName, FormatMs(singleRestoredCueMs));
                }
                else
                {
                    TxtFooterStatus.Text = string.Format("已载入槽位 {0:00}：{1}", single + 1, _settings.SongSlots[single].DisplayName);
                }
            }
            else if (skippedForCap > 0)
            {
                string cueNote = restoredCueCount > 0 ? string.Format("（其中 {0} 首已自动恢复记忆起点）", restoredCueCount) : string.Empty;
                TxtFooterStatus.Text = string.Format("已批量载入 {0} 首歌曲（共 {1} 个槽位）{2}，已达 20 槽位上限（其余 {3} 首未添加）",
                    updatedIndices.Count, _settings.SongSlots.Count, cueNote, skippedForCap);
            }
            else
            {
                string cueNote = restoredCueCount > 0 ? string.Format("（其中 {0} 首已自动恢复记忆起点）", restoredCueCount) : string.Empty;
                TxtFooterStatus.Text = string.Format("已批量载入 {0} 首歌曲（共 {1} 个槽位）{2}",
                    updatedIndices.Count, _settings.SongSlots.Count, cueNote);
            }
        }

        private void RemapBroadcastSlotQueue(int slotIndex, bool slotRemoved)
        {
            if (_settings == null || _settings.BroadcastSlotQueue == null) return;
            var updated = new List<int>(_settings.BroadcastSlotQueue.Count);
            foreach (int qIdx in _settings.BroadcastSlotQueue)
            {
                if (slotRemoved)
                {
                    if (qIdx == slotIndex) continue;
                    int mapped = (qIdx > slotIndex) ? (qIdx - 1) : qIdx;
                    if (mapped >= 0 && mapped < _settings.SongSlots.Count && !updated.Contains(mapped))
                        updated.Add(mapped);
                }
                else
                {
                    if (qIdx == slotIndex) continue;
                    if (qIdx >= 0 && qIdx < _settings.SongSlots.Count && !updated.Contains(qIdx))
                        updated.Add(qIdx);
                }
            }
            _settings.BroadcastSlotQueue = updated;
            if (_autoQueueCursor >= updated.Count)
            {
                _autoQueueCursor = updated.Count - 1;
            }
        }

        private bool TrimTrailingEmptySlots()
        {
            bool trimmed = false;
            while (_settings.SongSlots.Count > 1)
            {
                int last = _settings.SongSlots.Count - 1;
                if (!string.IsNullOrEmpty(_settings.SongSlots[last].FilePath))
                {
                    break;
                }
                _waveformCache.Remove(last);
                _settings.SongSlots.RemoveAt(last);
                trimmed = true;
            }
            if (trimmed && _settings.BroadcastSlotQueue != null)
            {
                _settings.BroadcastSlotQueue = _settings.BroadcastSlotQueue
                    .Where(idx => idx >= 0 && idx < _settings.SongSlots.Count)
                    .Distinct()
                    .ToList();
                if (_autoQueueCursor >= _settings.BroadcastSlotQueue.Count)
                {
                    _autoQueueCursor = _settings.BroadcastSlotQueue.Count - 1;
                }
            }
            return trimmed;
        }

        private void ClearSlot(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= _settings.SongSlots.Count) return;
            var slot = _settings.SongSlots[slotIndex];

            // Already empty: delete this slot and shift subsequent slots up cleanly
            if (string.IsNullOrEmpty(slot.FilePath))
            {
                if (_settings.SongSlots.Count <= 1) return;

                uint freedMods = slot.HotkeyModifiers;
                uint freedVk = slot.HotkeyVk;
                string freedLabel = slot.HotkeyLabel;
                string freedDevId = slot.HotkeyDeviceId;
                string freedDevLabel = slot.HotkeyDeviceLabel;

                _settings.SongSlots.RemoveAt(slotIndex);

                if (slotIndex < _settings.SongSlots.Count && _settings.SongSlots[slotIndex].HotkeyVk == 0 && freedVk != 0)
                {
                    _settings.SongSlots[slotIndex].HotkeyModifiers = freedMods;
                    _settings.SongSlots[slotIndex].HotkeyVk = freedVk;
                    _settings.SongSlots[slotIndex].HotkeyLabel = freedLabel;
                    _settings.SongSlots[slotIndex].HotkeyDeviceId = freedDevId;
                    _settings.SongSlots[slotIndex].HotkeyDeviceLabel = freedDevLabel;
                }

                if (_lastActiveSlot > slotIndex)
                {
                    _lastActiveSlot--;
                    AudioEngineNative.MMM_DeckRemapAfterSlotRemoved(slotIndex);
                }
                if (_lastDeckNativeSlot > slotIndex)
                {
                    _lastDeckNativeSlot--;
                }
                if (_eofNextSlotToPlay == slotIndex)
                {
                    _eofNextSlotToPlay = -1;
                }
                else if (_eofNextSlotToPlay > slotIndex)
                {
                    _eofNextSlotToPlay--;
                }
                if (_pflActiveSlot == slotIndex)
                {
                    StopPflPlayback();
                }
                else if (_pflActiveSlot > slotIndex)
                {
                    _pflActiveSlot--;
                    AudioEngineNative.MMM_PflRemapAfterSlotRemoved(slotIndex);
                }
                if (_lastPlayedSlot == slotIndex)
                {
                    _lastPlayedSlot = -1;
                }
                else if (_lastPlayedSlot > slotIndex)
                {
                    _lastPlayedSlot--;
                }
                if (_pendingTransition != null && _pendingTransition.Kind == PendingTransitionKind.Slot)
                {
                    if (_pendingTransition.SlotIndex == slotIndex) ClearPendingTransition();
                    else if (_pendingTransition.SlotIndex > slotIndex) _pendingTransition.SlotIndex--;
                }
                RemapBroadcastSlotQueue(slotIndex, slotRemoved: true);
                RemapPlayQueueAfterSlotChange(slotIndex, slotRemoved: true);

                TrimTrailingEmptySlots();
                _waveformCache.Clear();
                SaveSettings();
                RebuildSongPads();
                LoadAllWaveformsAsync();
                RegisterHotkeysIfEnabled();
                RefreshBroadcastAutoBarUi();
                TxtFooterStatus.Text = string.Format("已移除空槽位 [{0:00}]，后续歌曲已自动前移（当前共 {1} 个槽位）",
                    slotIndex + 1, _settings.SongSlots.Count);
                return;
            }

            string name = string.IsNullOrEmpty(slot.DisplayName) ? Path.GetFileName(slot.FilePath) : slot.DisplayName;
            bool confirm = DarkDialog.Confirm(
                this,
                "确认清空歌曲槽位",
                string.Format("确定清空槽位 [{0:00}] 中的歌曲「{1}」吗？\n\n（仅移除槽位引用，不会删除电脑上的原文件）",
                    slotIndex + 1, name),
                "确认清空", "取消", isDanger: true);
            if (!confirm) return;

            if (_lastActiveSlot == slotIndex) StopDeckPlayback();
            if (_pflActiveSlot == slotIndex) StopPflPlayback();
            if (_lastPlayedSlot == slotIndex) _lastPlayedSlot = -1;
            if (_pendingTransition != null && _pendingTransition.Kind == PendingTransitionKind.Slot && _pendingTransition.SlotIndex == slotIndex)
            {
                ClearPendingTransition();
            }
            if (!string.IsNullOrEmpty(slot.FilePath))
            {
                if (slot.StartPositionMs > 0) _settings.RememberCuePoint(slot.FilePath, slot.StartPositionMs);
                if (slot.EndPositionMs > 0) _settings.RememberTrimEndPoint(slot.FilePath, slot.EndPositionMs);
                if (slot.IntroEndMs > 0) _settings.RememberIntroPoint(slot.FilePath, slot.IntroEndMs);
            }
            slot.FilePath = string.Empty;
            slot.DisplayName = string.Empty;
            slot.StartPositionMs = 0;
            slot.EndPositionMs = 0;
            slot.IntroEndMs = 0;
            slot.DurationMs = 0;
            slot.TrackLufs = 0f;
            slot.LoudnessGain = 1.0f;
            slot.LoudnessFileSize = 0;
            slot.WaveformB64 = string.Empty;
            slot.WaveformFileSize = 0;
            _waveformCache.Remove(slotIndex);
            RemapBroadcastSlotQueue(slotIndex, slotRemoved: false);
            RemapPlayQueueAfterSlotChange(slotIndex, slotRemoved: false);
            bool trimmed = TrimTrailingEmptySlots();
            SaveSettings();
            RebuildSongPads();
            RegisterHotkeysIfEnabled();
            RefreshBroadcastAutoBarUi();

            if (!trimmed && slotIndex < _settings.SongSlots.Count)
            {
                TxtFooterStatus.Text = string.Format("已清空槽位 [{0:00}]（再次点击 ✕ 可删除该空槽位并前移后续歌曲）", slotIndex + 1);
            }
            else if (trimmed)
            {
                TxtFooterStatus.Text = string.Format("已清空并自动收起末尾空槽位（当前共 {0} 个槽位）", _settings.SongSlots.Count);
            }
        }

        private void BtnAddSlot_Click(object sender, RoutedEventArgs e)
        {
            if (_settings.SongSlots.Count >= 20)
            {
                DarkDialog.Info(this, "槽位已满", "最多支持添加 20 个歌曲候选槽位。", "知道了", isWarning: true);
                return;
            }

            var dlg = new OpenFileDialog
            {
                Title = "选择要添加的歌曲（可按 Ctrl/Shift 多选）",
                Filter = "音频文件|*.mp3;*.wav;*.flac;*.m4a;*.aac;*.wma;*.ogg;*.mp4|所有文件|*.*",
                Multiselect = true
            };
            if (dlg.ShowDialog(this) != true || dlg.FileNames == null || dlg.FileNames.Length == 0)
            {
                return;
            }

            var validFiles = dlg.FileNames
                .Where(f => !string.IsNullOrEmpty(f) && File.Exists(f) && AudioExtensions.Contains(Path.GetExtension(f).ToLowerInvariant()))
                .ToList();
            if (validFiles.Count == 0)
            {
                DarkDialog.Info(this, "格式不支持", "所选文件中没有支持的音频格式（MP3 / WAV / FLAC / M4A / AAC / WMA / OGG / MP4）。", "知道了", isWarning: true);
                return;
            }

            int addedCount = 0;
            int restoredCueCount = 0;
            int singleRestoredCueMs = 0;
            var addedIndices = new List<int>();
            foreach (var filePath in validFiles)
            {
                if (_settings.SongSlots.Count >= 20) break;
                int durMs = AudioEngineNative.MMM_ProbeAudioDurationMs(filePath);
                int recalledCue = _settings.RecallCuePoint(filePath, durMs);
                if (recalledCue > 0)
                {
                    restoredCueCount++;
                    singleRestoredCueMs = recalledCue;
                }
                var newSlot = new SongSlotConfig
                {
                    FilePath = filePath,
                    DisplayName = Path.GetFileNameWithoutExtension(filePath),
                    StartPositionMs = recalledCue,
                    DurationMs = durMs
                };
                _settings.RecallTrackMeta(newSlot);
                AssignFirstFreeNumpadHotkey(newSlot);
                _settings.SongSlots.Add(newSlot);
                addedIndices.Add(_settings.SongSlots.Count - 1);
                addedCount++;
            }

            SaveSettings();
            RebuildSongPads();
            RegisterHotkeysIfEnabled();
            foreach (var idx in addedIndices)
            {
                LoadSlotWaveformAsync(idx);
                AnalyzeSlotLoudnessAsync(idx);
            }

            Dispatcher.BeginInvoke(new Action(() =>
            {
                UpdateSongPadsViewportSnap(Math.Max(0, _settings.SongSlots.Count - GetVisibleSlotCount()));
            }), DispatcherPriority.Loaded);

            string cueSuffix = string.Empty;
            if (addedCount == 1 && singleRestoredCueMs > 0)
            {
                cueSuffix = string.Format("（已自动恢复记忆起点 {0}）", FormatMs(singleRestoredCueMs));
            }
            else if (restoredCueCount > 0)
            {
                cueSuffix = string.Format("（其中 {0} 首已自动恢复记忆起点）", restoredCueCount);
            }

            if (validFiles.Count > addedCount)
            {
                TxtFooterStatus.Text = string.Format("已添加 {0} 首歌曲{1}（已达 20 个槽位上限，其余 {2} 首未添加）",
                    addedCount, cueSuffix, validFiles.Count - addedCount);
            }
            else
            {
                TxtFooterStatus.Text = string.Format("已添加 {0} 首歌曲，当前共 {1} 个槽位{2}", addedCount, _settings.SongSlots.Count, cueSuffix);
            }
        }

        private void BtnRemoveSlot_Click(object sender, RoutedEventArgs e)
        {
            if (_settings.SongSlots.Count <= 1) return;
            int last = _settings.SongSlots.Count - 1;
            var lastSlot = _settings.SongSlots[last];
            if (!string.IsNullOrEmpty(lastSlot.FilePath))
            {
                string name = string.IsNullOrEmpty(lastSlot.DisplayName) ? Path.GetFileName(lastSlot.FilePath) : lastSlot.DisplayName;
                bool confirm = DarkDialog.Confirm(
                    this,
                    "确认减少候选槽位",
                    string.Format("最后一个槽位 [{0:00}] 中已载入歌曲：\n「{1}」\n\n确定要移除该槽位吗？移除后该槽位里的歌曲与起点设置将被清除（不会删除电脑原文件）。",
                        last + 1, name),
                    "确认移除", "取消", isDanger: true);
                if (!confirm) return;
            }
            if (_lastActiveSlot == last) StopDeckPlayback();
            if (_pflActiveSlot == last) StopPflPlayback();
            if (_lastPlayedSlot == last) _lastPlayedSlot = -1;
            if (_pendingTransition != null && _pendingTransition.Kind == PendingTransitionKind.Slot && _pendingTransition.SlotIndex == last)
            {
                ClearPendingTransition();
            }
            if (!string.IsNullOrEmpty(lastSlot.FilePath))
            {
                if (lastSlot.StartPositionMs > 0) _settings.RememberCuePoint(lastSlot.FilePath, lastSlot.StartPositionMs);
                if (lastSlot.EndPositionMs > 0) _settings.RememberTrimEndPoint(lastSlot.FilePath, lastSlot.EndPositionMs);
                if (lastSlot.IntroEndMs > 0) _settings.RememberIntroPoint(lastSlot.FilePath, lastSlot.IntroEndMs);
            }
            _waveformCache.Remove(last);
            _settings.SongSlots.RemoveAt(last);
            RemapBroadcastSlotQueue(last, slotRemoved: true);
            RemapPlayQueueAfterSlotChange(last, slotRemoved: true);
            SaveSettings();
            RebuildSongPads();
            RegisterHotkeysIfEnabled();
            RefreshBroadcastAutoBarUi();
            TxtFooterStatus.Text = string.Format("已移除最后一个槽位，当前共 {0} 个槽位", _settings.SongSlots.Count);
        }

        private void TriggerSlot(int slotIndex, bool forceRestart)
        {
            if (slotIndex < 0 || slotIndex >= _settings.SongSlots.Count) return;
            var slot = _settings.SongSlots[slotIndex];
            if (string.IsNullOrEmpty(slot.FilePath) || !File.Exists(slot.FilePath))
            {
                TxtFooterStatus.Text = string.Format("槽位 {0:00} 暂未载入歌曲，请点击右侧「选歌」按钮或直接拖入音频文件", slotIndex + 1);
                return;
            }

            // Protect audience while this slot is in headphone-only preview (PFL)
            if (!forceRestart && _pflActiveSlot == slotIndex)
            {
                TxtFooterStatus.Text = string.Format("槽位 [{0:00}] 正在耳机预听（仅自己听）；取消「预听」按钮后才会向观众输出", slotIndex + 1);
                return;
            }

            // Guard against starting silent background playback while Master Mute is active
            if (_isMasterMuted)
            {
                TxtFooterStatus.Text = "当前处于「紧急静音」状态，请先取消紧急静音再播放歌曲";
                return;
            }

            // Going live on main deck automatically stops headphone-only preview on other slots
            if (_pflActiveSlot >= 0) StopPflPlayback();

            // If already fading out to this exact target slot, keep the transition running without resetting
            if (!forceRestart && _pendingTransition != null &&
                _pendingTransition.Kind == PendingTransitionKind.Slot &&
                _pendingTransition.SlotIndex == slotIndex)
            {
                TxtFooterStatus.Text = string.Format("↘ 旧歌淡出中，即将淡入 [{0:00}] {1}", slotIndex + 1, slot.DisplayName);
                return;
            }

            // Clicking / pressing the currently active song toggles Pause <-> Resume (or cancels outgoing fade)
            if (!forceRestart && _lastActiveSlot == slotIndex)
            {
                if (_pendingTransition != null)
                {
                    ClearPendingTransition();
                    PlaySlotImmediateCore(slotIndex, Math.Max(0, _lastDeckPosMs), fadeInMs: 350);
                    return;
                }
                if (_lastDeckPaused) ResumeActiveSlot();
                else PauseActiveSlot();
                return;
            }

            if (!_autoSuppressManualCancel && (_autoPhase == AutoBroadcastPhase.AiringTimeSignal || _autoPhase == AutoBroadcastPhase.BreathingGap || _autoPhase == AutoBroadcastPhase.PreparingTimeSignal || _autoPhase == AutoBroadcastPhase.PlayingProgramQueue || _autoActiveFolderPath.Length > 0))
            {
                CancelAutoBroadcastFlow(keepPlayingQueue: false);
            }

            if (!_isRunning)
            {
                TxtFooterStatus.Text = "调音台已停止，请先点击左下角「启动调音台」（预听功能仍可独立使用）";
                return;
            }
            if (!_autoSuppressManualCancel)
            {
                ConsumeSlotIfInPlayQueue(slotIndex);
            }

            int startMs = Math.Max(0, slot.StartPositionMs);
            int fadeHalfMs = GetSequentialFadeHalfMs();
            if (fadeHalfMs > 0 && HasAudibleOutgoingDeck())
            {
                BeginSequentialTransition(new PendingDeckTransition
                {
                    Kind = PendingTransitionKind.Slot,
                    SlotIndex = slotIndex,
                    StartMs = startMs,
                    FadeInMs = fadeHalfMs
                }, fadeHalfMs, string.Format("[{0:00}] {1}", slotIndex + 1, slot.DisplayName));
                return;
            }

            ClearPendingTransition();
            PlaySlotImmediateCore(slotIndex, startMs, fadeInMs: 0);
        }

        private void UpdateTransportNowPlayingImmediate(int slotIndex, bool isPaused, int posMs, int durMs)
        {
            if (slotIndex < 0 || slotIndex >= _settings.SongSlots.Count) return;
            var slot = _settings.SongSlots[slotIndex];
            int effDur = durMs > 0 ? durMs : slot.DurationMs;
            TxtNowPlaying.Text = string.Format("{0} [{1:00}] {2}",
                isPaused ? "已暂停" : "正在播放", slotIndex + 1, slot.DisplayName);
            if (!TransportWaveform.IsDragging && !TransportWaveform.IsTrimDragging)
            {
                int effEnd = GetEffectiveEndMs(slot, effDur);
                int effRangeDur = GetEffectiveDurationMs(slot, effDur);
                int effPos = Math.Max(0, Math.Min(effRangeDur, posMs - Math.Max(0, slot.StartPositionMs)));
                TxtNowTime.Text = string.Format("{0} / {1}", FormatMs(effPos), FormatMs(effRangeDur));
                if (TxtNowRemaining != null)
                {
                    int remMs = Math.Max(0, effEnd - posMs);
                    TxtNowRemaining.Text = string.Format("剩余 {0}", FormatMs(remMs));
                }
            }
            byte[] activePeaks = null;
            _waveformCache.TryGetValue(slotIndex, out activePeaks);
            if (TransportWaveform.Peaks != activePeaks) TransportWaveform.Peaks = activePeaks;
            TransportWaveform.SetState(
                effDur > 0 ? (double)posMs / effDur : 0.0,
                effDur > 0 ? (double)slot.StartPositionMs / effDur : 0.0,
                true, isPaused, false,
                effDur > 0 ? (double)slot.IntroEndMs / effDur : 0.0,
                GetTrimEndRatio(slot, effDur));
            UpdateIntroCountdownUi(slot, posMs);
        }

        private int GetVisibleSlotCount()
        {
            if (SongPadsHostGrid == null || SongPadsHostGrid.ActualHeight < MinPadHeight) return 5;
            double avail = SongPadsHostGrid.ActualHeight;
            int maxFit = Math.Max(1, (int)Math.Floor((avail + PadGap + 0.5) / (MinPadHeight + PadGap)));
            int preferred = Math.Max(1, (int)Math.Round((avail + PadGap) / (PadHeight + PadGap)));
            return Math.Min(maxFit, preferred);
        }

        private void SongPadsHostGrid_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (_isInSizeMoveLoop)
            {
                // Coalesce cascading pad-height mutations until mouse releases the resize border
                _pendingViewportSnapAfterSizeMove = true;
                return;
            }
            UpdateSongPadsViewportSnap();
        }

        private void UpdateSongPadsViewportSnap(int? preferredTopSlot = null)
        {
            if (SongPadsHostGrid == null || SongPadsScrollViewer == null) return;
            double avail = SongPadsHostGrid.ActualHeight;
            if (avail < MinPadHeight) return;

            int visibleSlots = GetVisibleSlotCount();
            double exactPadH = Math.Max(MinPadHeight, (avail - (visibleSlots - 1) * PadGap) / visibleSlots);
            int curTop = preferredTopSlot.HasValue
                ? preferredTopSlot.Value
                : (int)Math.Round(SongPadsScrollViewer.VerticalOffset / CurrentPadPitch);

            _currentPadHeight = exactPadH;
            for (int i = 0; i < _padUis.Count; i++)
            {
                var root = _padUis[i].RootBorder;
                if (root != null && Math.Abs(root.Height - exactPadH) > 0.1)
                {
                    root.Height = exactPadH;
                }
            }
            if (!double.IsNaN(SongPadsScrollViewer.Height))
            {
                SongPadsScrollViewer.ClearValue(FrameworkElement.HeightProperty);
            }

            int maxTop = Math.Max(0, _padUis.Count - visibleSlots);
            int targetTop = Math.Max(0, Math.Min(maxTop, curTop));
            SongPadsScrollViewer.ScrollToVerticalOffset(targetTop * CurrentPadPitch);
        }

        private void SongPadsScrollViewer_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (SongPadsScrollViewer == null || e.Delta == 0) return;
            if (_isPadDragging)
            {
                double nextY = SongPadsScrollViewer.VerticalOffset - (e.Delta / 120.0) * 44.0;
                if (nextY < 0) nextY = 0;
                if (nextY > SongPadsScrollViewer.ScrollableHeight) nextY = SongPadsScrollViewer.ScrollableHeight;
                SongPadsScrollViewer.ScrollToVerticalOffset(nextY);
                if (SongPadsHostGrid != null)
                {
                    UpdatePadDragVisual(Mouse.GetPosition(SongPadsHostGrid));
                }
                e.Handled = true;
                return;
            }
            int visibleSlots = GetVisibleSlotCount();
            int maxTop = Math.Max(0, _padUis.Count - visibleSlots);
            if (maxTop <= 0) return;

            int steps = Math.Max(1, Math.Abs(e.Delta) / 120);
            int dir = e.Delta < 0 ? 1 : -1;
            int curTop = (int)Math.Round(SongPadsScrollViewer.VerticalOffset / CurrentPadPitch);
            int nextTop = Math.Max(0, Math.Min(maxTop, curTop + dir * steps));
            SongPadsScrollViewer.ScrollToVerticalOffset(nextTop * CurrentPadPitch);
            e.Handled = true;
        }

        private void EnsureSlotVisibleCentered(int slotIndex)
        {
            if (SongPadsScrollViewer == null) return;
            int totalSlots = _padUis.Count;
            if (slotIndex < 0 || slotIndex >= totalSlots) return;

            double viewHeight = SongPadsScrollViewer.ViewportHeight;
            if (viewHeight <= 1.0) return;

            int visibleSlots = GetVisibleSlotCount();
            int maxTop = Math.Max(0, totalSlots - visibleSlots);
            double viewTop = SongPadsScrollViewer.VerticalOffset;

            double padTop = slotIndex * CurrentPadPitch;
            double padBottom = padTop + _currentPadHeight;

            // Already completely visible inside current viewport: do NOT jump/scroll.
            if (padTop >= viewTop - 1.0 && padBottom <= viewTop + viewHeight + 1.0) return;

            // Snap cleanly to whole-slot boundaries with the target slot centered.
            int targetTop = slotIndex - (visibleSlots - 1) / 2;
            targetTop = Math.Max(0, Math.Min(maxTop, targetTop));
            SongPadsScrollViewer.ScrollToVerticalOffset(targetTop * CurrentPadPitch);
        }

        private void ResetTransportUiToIdle()
        {
            _lastActiveSlot = -1;
            _lastDeckNativeSlot = -1;
            _wasSpecialSlotPlaying = false;
            _queueFileAdvancePending = false;
            _autoFolderAdvancePending = false;
            _autoAdvanceOnEofPending = false;
            _eofNextSlotToPlay = -1;
            _activeQueueFilePath = string.Empty;
            _activeQueueTrackName = string.Empty;
            _activeQueueFileDurMs = 0;
            _autoPrepGen++;
            _autoPendingBroadcastSteps.Clear();
            _autoCurrentClipStageLabel = string.Empty;
            _autoCurrentClipNowPlaying = string.Empty;
            _lastDeckPaused = false;
            _lastIsFadingOut = false;
            _lastDeckDuckAutoPaused = false;
            _lastDeckPosMs = 0;
            _lastDeckDurMs = 0;
            UpdatePadHighlights(-1, false, 0, 0);
            UpdateStopHotkeyLabel();
            TxtNowPlaying.Text = "当前未播放歌曲 — 点击任意槽位或按快捷键立刻播放";
            TxtNowTime.Text = "00:00 / 00:00";
            if (TxtNowRemaining != null) TxtNowRemaining.Text = "剩余 00:00";
            if (IntroCountdownBadge != null) IntroCountdownBadge.Visibility = Visibility.Collapsed;
            TransportWaveform.Peaks = null;
            TransportWaveform.SetState(0, 0, false, false, false, 0.0);
            UpdateSignalFlowDisplay();
            UpdatePlayQueueVisuals();
        }

        private void TogglePlayPauseDeck()
        {
            if (_lastDeckNativeSlot == SpecialSlotTimeSignal)
            {
                TxtFooterStatus.Text = "正在播报整点报时，点击「停止」或「淡出停止」可中止";
                return;
            }
            if (_lastDeckNativeSlot == SpecialSlotFolderTrack || _lastDeckNativeSlot == SpecialSlotQueueFile)
            {
                if (_lastDeckPaused) ResumeActiveSlot();
                else PauseActiveSlot();
                return;
            }
            if (_lastActiveSlot >= 0)
            {
                TriggerSlot(_lastActiveSlot, forceRestart: false);
                return;
            }
            if (GetSelectedDeckPlayMode() == 3 && _playQueue.Count > 0)
            {
                StartNextPlayQueueItem(useFadeIn: false);
                return;
            }

            int pick = (_lastPlayedSlot >= 0 && _lastPlayedSlot < _settings.SongSlots.Count &&
                        !string.IsNullOrEmpty(_settings.SongSlots[_lastPlayedSlot].FilePath) &&
                        File.Exists(_settings.SongSlots[_lastPlayedSlot].FilePath))
                ? _lastPlayedSlot
                : _settings.SongSlots.FindIndex(s => !string.IsNullOrEmpty(s.FilePath) && File.Exists(s.FilePath));

            if (pick >= 0)
            {
                TriggerSlot(pick, forceRestart: true);
            }
            else
            {
                TxtFooterStatus.Text = "歌单暂无歌曲，请点击右上角「＋ 添加」选歌";
            }
        }

        private void StopDeckPlayback()
        {
            ClearPendingTransition();
            CancelAutoBroadcastFlow(keepPlayingQueue: false);
            AudioEngineNative.MMM_DeckStop();
            ResetTransportUiToIdle();
        }

        private void PauseActiveSlot()
        {
            ClearPendingTransition();
            if (_lastDeckNativeSlot == SpecialSlotFolderTrack || _lastDeckNativeSlot == SpecialSlotQueueFile)
            {
                if (_lastDeckPaused) return;
                AudioEngineNative.MMM_DeckSetPaused(1);
                _lastDeckPaused = true;
                UpdateStopHotkeyLabel();
                UpdateSignalFlowDisplay();
                TxtFooterStatus.Text = _lastDeckNativeSlot == SpecialSlotQueueFile
                    ? string.Format("已暂停待播曲目：{0}（点「继续」或按播停键恢复）", _activeQueueTrackName)
                    : string.Format("已暂停节目单曲目：{0}（点「继续」或按播停键恢复）", _autoActiveFolderTrackName);
                return;
            }
            if (_lastActiveSlot < 0 || _lastActiveSlot >= _settings.SongSlots.Count || _lastDeckPaused) return;
            int slotIndex = _lastActiveSlot;
            var slot = _settings.SongSlots[slotIndex];
            AudioEngineNative.MMM_DeckSetPaused(1);
            _lastDeckPaused = true;
            int effDur = _lastDeckDurMs > 0 ? _lastDeckDurMs : slot.DurationMs;
            UpdatePadHighlights(slotIndex, true, _lastDeckPosMs, effDur);
            UpdateTransportNowPlayingImmediate(slotIndex, true, _lastDeckPosMs, effDur);
            EnsureSlotVisibleCentered(slotIndex);
            UpdateStopHotkeyLabel();
            UpdateSignalFlowDisplay();
            TxtFooterStatus.Text = string.Format("已暂停 [{0:00}] {1}（点「继续」或再按同一首继续；点其他歌才归零）",
                slotIndex + 1, slot.DisplayName);
        }

        private void ResumeActiveSlot()
        {
            if (_lastDeckNativeSlot == SpecialSlotFolderTrack || _lastDeckNativeSlot == SpecialSlotQueueFile)
            {
                if (!_lastDeckPaused) return;
                AudioEngineNative.MMM_DeckSetPaused(0);
                _lastDeckPaused = false;
                UpdateStopHotkeyLabel();
                UpdateSignalFlowDisplay();
                TxtFooterStatus.Text = _lastDeckNativeSlot == SpecialSlotQueueFile
                    ? string.Format("继续播放待播曲目：{0}", _activeQueueTrackName)
                    : string.Format("继续播放节目单曲目：{0}", _autoActiveFolderTrackName);
                return;
            }
            if (_lastActiveSlot < 0 || _lastActiveSlot >= _settings.SongSlots.Count || !_lastDeckPaused) return;
            int slotIndex = _lastActiveSlot;
            var slot = _settings.SongSlots[slotIndex];
            AudioEngineNative.MMM_DeckSetPaused(0);
            _lastDeckPaused = false;
            int effDur = _lastDeckDurMs > 0 ? _lastDeckDurMs : slot.DurationMs;
            UpdatePadHighlights(slotIndex, false, _lastDeckPosMs, effDur);
            UpdateTransportNowPlayingImmediate(slotIndex, false, _lastDeckPosMs, effDur);
            EnsureSlotVisibleCentered(slotIndex);
            UpdateStopHotkeyLabel();
            UpdateSignalFlowDisplay();
            TxtFooterStatus.Text = string.Format("继续播放 [{0:00}] {1}", slotIndex + 1, slot.DisplayName);
        }

        private void BtnPlayPauseDeck_Click(object sender, RoutedEventArgs e)
        {
            // Dedicated Play / Resume button: NEVER pauses active playback.
            if (_lastDeckNativeSlot == SpecialSlotTimeSignal)
            {
                TxtFooterStatus.Text = "正在播报整点报时，点击「停止」或「淡出停止」可中止";
                return;
            }
            if (_lastDeckNativeSlot == SpecialSlotFolderTrack || _lastDeckNativeSlot == SpecialSlotQueueFile)
            {
                if (_lastDeckPaused) ResumeActiveSlot();
                else TxtFooterStatus.Text = _lastDeckNativeSlot == SpecialSlotQueueFile
                    ? string.Format("正在队列连播：{0}（点击右侧「暂停」按钮可暂停）", _activeQueueTrackName)
                    : string.Format("正在连播节目单曲目：{0}（点击右侧「暂停」按钮可暂停）", _autoActiveFolderTrackName);
                return;
            }
            if (_lastActiveSlot >= 0)
            {
                if (_lastDeckPaused)
                {
                    ResumeActiveSlot();
                }
                else
                {
                    EnsureSlotVisibleCentered(_lastActiveSlot);
                    TxtFooterStatus.Text = string.Format("正在播放 [{0:00}] {1}（点击右侧「暂停」按钮可暂停）",
                        _lastActiveSlot + 1, _settings.SongSlots[_lastActiveSlot].DisplayName);
                }
                return;
            }
            if (GetSelectedDeckPlayMode() == 3 && _playQueue.Count > 0)
            {
                StartNextPlayQueueItem(useFadeIn: false);
                return;
            }

            int pick = (_lastPlayedSlot >= 0 && _lastPlayedSlot < _settings.SongSlots.Count &&
                        !string.IsNullOrEmpty(_settings.SongSlots[_lastPlayedSlot].FilePath) &&
                        File.Exists(_settings.SongSlots[_lastPlayedSlot].FilePath))
                ? _lastPlayedSlot
                : _settings.SongSlots.FindIndex(s => !string.IsNullOrEmpty(s.FilePath) && File.Exists(s.FilePath));

            if (pick >= 0)
            {
                TriggerSlot(pick, forceRestart: true);
            }
            else
            {
                TxtFooterStatus.Text = "歌单暂无歌曲，请点击右上角「＋ 添加」选歌";
            }
        }

        private void BtnPauseDeck_Click(object sender, RoutedEventArgs e)
        {
            // Dedicated Pause button: NEVER starts or resumes playback.
            if (_lastDeckNativeSlot == SpecialSlotTimeSignal)
            {
                TxtFooterStatus.Text = "整点报时不支持暂停，点击「停止」或「淡出停止」可中止";
                return;
            }
            if (_lastDeckNativeSlot == SpecialSlotFolderTrack || _lastDeckNativeSlot == SpecialSlotQueueFile)
            {
                if (!_lastDeckPaused) PauseActiveSlot();
                else TxtFooterStatus.Text = "当前已暂停（点击左侧「继续」恢复播放）";
                return;
            }
            if (_lastActiveSlot >= 0 && !_lastDeckPaused)
            {
                PauseActiveSlot();
            }
            else if (_lastActiveSlot >= 0 && _lastDeckPaused)
            {
                TxtFooterStatus.Text = "当前已暂停（点击左侧「继续」恢复播放）";
            }
            else
            {
                TxtFooterStatus.Text = "当前没有正在播放的歌曲";
            }
        }

        private void BtnStopDeck_Click(object sender, RoutedEventArgs e)
        {
            StopDeckPlayback();
            TxtFooterStatus.Text = "已停止歌曲并归零重置";
        }

        private void BtnRestartDeck_Click(object sender, RoutedEventArgs e)
        {
            if (_lastActiveSlot >= 0) TriggerSlot(_lastActiveSlot, forceRestart: true);
        }

        private void BtnSetDeckCue_Click(object sender, RoutedEventArgs e)
        {
            if (_lastActiveSlot >= 0)
            {
                SetSlotCuePointFromCurrent(_lastActiveSlot);
            }
            else
            {
                TxtFooterStatus.Text = "当前未播放歌曲，请先播放并拖到目标位置后再点「设起点」";
            }
        }

        private int GetSelectedDeckPlayMode()
        {
            if (RbPlaySingleLoop != null && RbPlaySingleLoop.IsChecked == true) return 1;
            if (RbPlayListAuto != null && RbPlayListAuto.IsChecked == true) return 2;
            if (RbPlayQueue != null && RbPlayQueue.IsChecked == true) return 3;
            return 0;
        }

        private void SetDeckPlayModeRadio(int mode)
        {
            if (RbPlaySingleStop == null || RbPlaySingleLoop == null || RbPlayListAuto == null) return;
            _isProgrammaticPlayModeChange = true;
            try
            {
                RbPlaySingleStop.IsChecked = (mode == 0);
                RbPlaySingleLoop.IsChecked = (mode == 1);
                RbPlayListAuto.IsChecked = (mode == 2);
                if (RbPlayQueue != null) RbPlayQueue.IsChecked = (mode == 3);
            }
            finally
            {
                _isProgrammaticPlayModeChange = false;
            }
        }

        private float GetEffectiveTrackGain(SongSlotConfig slot)
        {
            if (ChkLoudnessNorm != null && ChkLoudnessNorm.IsChecked == true && slot != null && slot.LoudnessGain > 0.1f)
            {
                return slot.LoudnessGain;
            }
            return 1.0f;
        }

        private void ClearPendingTransition()
        {
            _pendingTransition = null;
            _pendingTransitionReadyUtc = DateTime.MinValue;
        }

        private int GetSequentialFadeHalfMs()
        {
            if (ChkCrossfade != null && ChkCrossfade.IsChecked == true)
            {
                return Math.Max(300, (int)Math.Round(SldCrossfadeSec.Value * 500.0));
            }
            return 0;
        }

        private bool HasAudibleOutgoingDeck()
        {
            bool hasActive = (_lastActiveSlot >= 0 || _lastDeckNativeSlot == SpecialSlotFolderTrack || _lastDeckNativeSlot == SpecialSlotQueueFile || _lastDeckNativeSlot == SpecialSlotTimeSignal);
            return hasActive && !_lastDeckPaused && !_lastDeckDuckAutoPaused;
        }

        private void BeginSequentialTransition(PendingDeckTransition next, int fadeOutMs, string statusDesc)
        {
            if (next == null) return;
            _pendingTransition = next;
            _pendingTransitionReadyUtc = DateTime.MinValue;
            if (!_lastIsFadingOut)
            {
                AudioEngineNative.MMM_DeckFadeOutStop(Math.Max(200, fadeOutMs));
                _lastIsFadingOut = true;
            }
            TxtFooterStatus.Text = string.Format("↘ 旧歌淡出中 → 即将淡入 {0}（绝不混叠）", statusDesc);
        }

        private void ExecutePendingTransition(PendingDeckTransition pending)
        {
            if (pending == null || !_isRunning || _isMasterMuted) return;
            if (pending.Kind == PendingTransitionKind.AutoNextProgramTrack)
            {
                StartNextProgramTrack(useFadeIn: true, overrideFadeInMs: pending.FadeInMs);
            }
            else if (pending.Kind == PendingTransitionKind.PlayQueueNext)
            {
                StartNextPlayQueueItem(useFadeIn: true, overrideFadeInMs: pending.FadeInMs);
            }
            else if (pending.Kind == PendingTransitionKind.Slot)
            {
                PlaySlotImmediateCore(pending.SlotIndex, pending.StartMs, pending.FadeInMs);
            }
        }

        private int FindNextLoadedSlot(int fromSlot)
        {
            if (_settings == null || _settings.SongSlots.Count == 0) return -1;
            int n = _settings.SongSlots.Count;
            for (int step = 1; step <= n; step++)
            {
                int idx = (fromSlot + step) % n;
                var sl = _settings.SongSlots[idx];
                if (!string.IsNullOrEmpty(sl.FilePath) && File.Exists(sl.FilePath))
                {
                    return idx;
                }
            }
            return -1;
        }

        private void DeckPlayMode_Checked(object sender, RoutedEventArgs e)
        {
            if (_isInitializing || _isProgrammaticPlayModeChange) return;
            int mode = GetSelectedDeckPlayMode();
            if (mode == 3)
            {
                if (_playQueue.Count == 0)
                {
                    SetDeckPlayModeRadio(_preQueueDeckPlayMode);
                    AudioEngineNative.MMM_DeckSetLoop(_preQueueDeckPlayMode == 1 ? 1 : 0);
                    UpdatePlayQueueVisuals();
                    return;
                }
                AudioEngineNative.MMM_DeckSetLoop(0);
                UpdatePlayQueueVisuals();
                TxtFooterStatus.Text = string.Format("已切回「队列连播」（待播 {0} 首，播完自动恢复{1}）", _playQueue.Count, FormatDeckPlayModeName(_preQueueDeckPlayMode));
                return;
            }
            _preQueueDeckPlayMode = mode;
            AudioEngineNative.MMM_DeckSetLoop(mode == 1 ? 1 : 0);
            UpdatePlayQueueVisuals();
            SaveSettings();
            if (_playQueue.Count > 0)
            {
                TxtFooterStatus.Text = string.Format("已恢复为「{0}」（待播队列剩余 {1} 首已暂存，点右上角「队列({1})」可随时续播）",
                    FormatDeckPlayModeName(mode), _playQueue.Count);
            }
            else
            {
                TxtFooterStatus.Text = "播控模式已切换为：" + FormatDeckPlayModeName(mode);
            }
        }

        private static string FormatDeckPlayModeName(int mode)
        {
            return mode == 1 ? "单曲循环" : (mode == 2 ? "列表连播" : "单曲停");
        }

        private static readonly string[] QueueSupportedExts = { ".mp3", ".wav", ".flac", ".m4a", ".aac", ".wma", ".ogg", ".mp4" };

        private int FindSlotInPlayQueue(int slotIndex)
        {
            for (int i = 0; i < _playQueue.Count; i++)
            {
                if (_playQueue[i].SlotIndex == slotIndex) return i;
            }
            return -1;
        }

        private void ActivateQueueModeIfNeeded()
        {
            int cur = GetSelectedDeckPlayMode();
            if (cur != 3)
            {
                _preQueueDeckPlayMode = (cur >= 0 && cur <= 2) ? cur : 1;
                SetDeckPlayModeRadio(3);
            }
            AudioEngineNative.MMM_DeckSetLoop(0);
        }

        private void RestorePreQueuePlayModeIfEmpty()
        {
            if (_playQueue.Count > 0) return;
            if (GetSelectedDeckPlayMode() == 3)
            {
                int restore = (_preQueueDeckPlayMode >= 0 && _preQueueDeckPlayMode <= 2) ? _preQueueDeckPlayMode : 1;
                SetDeckPlayModeRadio(restore);
                AudioEngineNative.MMM_DeckSetLoop(restore == 1 ? 1 : 0);
            }
        }

        private void ToggleSlotInPlayQueue(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= _settings.SongSlots.Count) return;
            if (FindSlotInPlayQueue(slotIndex) >= 0)
            {
                RemoveSlotFromPlayQueue(slotIndex, announce: true);
            }
            else
            {
                EnqueueSlotToPlayQueue(slotIndex, insertFront: false);
            }
        }

        private void EnqueueSlotToPlayQueue(int slotIndex, bool insertFront)
        {
            if (slotIndex < 0 || slotIndex >= _settings.SongSlots.Count) return;
            var slot = _settings.SongSlots[slotIndex];
            if (string.IsNullOrEmpty(slot.FilePath) || !File.Exists(slot.FilePath))
            {
                TxtFooterStatus.Text = string.Format("槽位 [{0:00}] 暂无音频文件，无法加入待播队列", slotIndex + 1);
                return;
            }

            int existing = FindSlotInPlayQueue(slotIndex);
            PlayQueueItem item;
            if (existing >= 0)
            {
                item = _playQueue[existing];
                _playQueue.RemoveAt(existing);
            }
            else
            {
                item = new PlayQueueItem { SlotIndex = slotIndex };
            }
            item.FilePath = slot.FilePath;
            item.DisplayName = string.IsNullOrEmpty(slot.DisplayName) ? Path.GetFileNameWithoutExtension(slot.FilePath) : slot.DisplayName;
            item.DurationMs = GetEffectiveDurationMs(slot, slot.DurationMs);

            if (insertFront) _playQueue.Insert(0, item);
            else _playQueue.Add(item);

            ActivateQueueModeIfNeeded();
            UpdatePlayQueueVisuals();
            TxtFooterStatus.Text = insertFront
                ? string.Format("已插队到下一首：[{0:00}] {1}（待播 {2} 首）", slotIndex + 1, item.DisplayName, _playQueue.Count)
                : string.Format("已加入待播队列第 {0} 位：[{1:00}] {2}", _playQueue.Count, slotIndex + 1, item.DisplayName);
        }

        private void RemoveSlotFromPlayQueue(int slotIndex, bool announce)
        {
            int idx = FindSlotInPlayQueue(slotIndex);
            if (idx < 0) return;
            string name = _playQueue[idx].DisplayName;
            _playQueue.RemoveAt(idx);
            bool wasEmpty = (_playQueue.Count == 0 && GetSelectedDeckPlayMode() == 3);
            RestorePreQueuePlayModeIfEmpty();
            UpdatePlayQueueVisuals();
            if (announce)
            {
                TxtFooterStatus.Text = wasEmpty
                    ? string.Format("已移出 [{0:00}] {1}（队列已空，自动恢复{2}）", slotIndex + 1, name, FormatDeckPlayModeName(_preQueueDeckPlayMode))
                    : string.Format("已移出待播队列：[{0:00}] {1}（剩余 {2} 首）", slotIndex + 1, name, _playQueue.Count);
            }
        }

        private void ConsumeSlotIfInPlayQueue(int slotIndex)
        {
            int removed = 0;
            for (int i = _playQueue.Count - 1; i >= 0; i--)
            {
                if (_playQueue[i].SlotIndex == slotIndex)
                {
                    _playQueue.RemoveAt(i);
                    removed++;
                }
            }
            if (removed > 0)
            {
                RestorePreQueuePlayModeIfEmpty();
                UpdatePlayQueueVisuals();
            }
        }

        private void SyncPlayQueueSlotReplaced(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= _settings.SongSlots.Count) return;
            var slot = _settings.SongSlots[slotIndex];
            bool changed = false;
            for (int i = _playQueue.Count - 1; i >= 0; i--)
            {
                if (_playQueue[i].SlotIndex != slotIndex) continue;
                if (string.IsNullOrEmpty(slot.FilePath) || !File.Exists(slot.FilePath))
                {
                    _playQueue.RemoveAt(i);
                }
                else
                {
                    _playQueue[i].FilePath = slot.FilePath;
                    _playQueue[i].DisplayName = string.IsNullOrEmpty(slot.DisplayName) ? Path.GetFileNameWithoutExtension(slot.FilePath) : slot.DisplayName;
                    _playQueue[i].DurationMs = GetEffectiveDurationMs(slot, slot.DurationMs);
                }
                changed = true;
            }
            if (changed)
            {
                RestorePreQueuePlayModeIfEmpty();
                UpdatePlayQueueVisuals();
            }
        }

        private void RemapPlayQueueAfterSlotChange(int slotIndex, bool slotRemoved)
        {
            bool changed = false;
            for (int i = _playQueue.Count - 1; i >= 0; i--)
            {
                int qSlot = _playQueue[i].SlotIndex;
                if (qSlot < 0) continue;
                if (qSlot == slotIndex)
                {
                    _playQueue.RemoveAt(i);
                    changed = true;
                }
                else if (slotRemoved && qSlot > slotIndex)
                {
                    _playQueue[i].SlotIndex = qSlot - 1;
                    changed = true;
                }
            }
            if (changed)
            {
                RestorePreQueuePlayModeIfEmpty();
                UpdatePlayQueueVisuals();
            }
        }

        private void AddExternalFilesToPlayQueue(IEnumerable<string> paths, bool insertFront)
        {
            var added = new List<PlayQueueItem>();
            foreach (var p in paths)
            {
                if (string.IsNullOrWhiteSpace(p) || !File.Exists(p)) continue;
                string ext = Path.GetExtension(p).ToLowerInvariant();
                if (!QueueSupportedExts.Contains(ext)) continue;
                added.Add(new PlayQueueItem
                {
                    SlotIndex = -1,
                    FilePath = p,
                    DisplayName = Path.GetFileNameWithoutExtension(p),
                    DurationMs = 0
                });
            }
            if (added.Count == 0)
            {
                TxtFooterStatus.Text = "所选内容中未找到支持的音频文件（MP3 / WAV / FLAC / M4A / AAC / OGG）";
                return;
            }

            if (insertFront)
            {
                for (int i = added.Count - 1; i >= 0; i--) _playQueue.Insert(0, added[i]);
            }
            else
            {
                _playQueue.AddRange(added);
            }

            ActivateQueueModeIfNeeded();
            UpdatePlayQueueVisuals();
            TxtFooterStatus.Text = string.Format("已向待播队列添加 {0} 首本地歌曲（当前共 {1} 首，播完自动恢复{2}）",
                added.Count, _playQueue.Count, FormatDeckPlayModeName(_preQueueDeckPlayMode));

            var toProbe = added.Take(30).ToList();
            _ = System.Threading.Tasks.Task.Run(() =>
            {
                bool anyUpdated = false;
                foreach (var it in toProbe)
                {
                    try
                    {
                        int dur = AudioEngineNative.MMM_ProbeAudioDurationMs(it.FilePath);
                        if (dur > 0)
                        {
                            it.DurationMs = dur;
                            anyUpdated = true;
                        }
                    }
                    catch { }
                }
                if (anyUpdated)
                {
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (PlayQueuePopup != null && PlayQueuePopup.IsOpen)
                        {
                            RebuildPlayQueuePopupList();
                        }
                    }));
                }
            });
        }

        private void StartNextPlayQueueItem(bool useFadeIn, int overrideFadeInMs = 0)
        {
            if (_isQueueDragging) FinishQueueDrag(commit: false);
            if (!_isRunning || _isMasterMuted)
            {
                if (!_isRunning) TxtFooterStatus.Text = "请先点击左下角「启动调音台」，再播放待播队列";
                else TxtFooterStatus.Text = "当前处于「紧急静音」状态，请先取消紧急静音再切歌";
                return;
            }

            PlayQueueItem next = null;
            while (_playQueue.Count > 0)
            {
                var cand = _playQueue[0];
                _playQueue.RemoveAt(0);
                if (cand.SlotIndex >= 0)
                {
                    if (cand.SlotIndex < _settings.SongSlots.Count &&
                        !string.IsNullOrEmpty(_settings.SongSlots[cand.SlotIndex].FilePath) &&
                        File.Exists(_settings.SongSlots[cand.SlotIndex].FilePath))
                    {
                        next = cand;
                        break;
                    }
                }
                else if (!string.IsNullOrEmpty(cand.FilePath) && File.Exists(cand.FilePath))
                {
                    next = cand;
                    break;
                }
            }

            bool queueNowEmpty = (_playQueue.Count == 0);
            if (queueNowEmpty)
            {
                RestorePreQueuePlayModeIfEmpty();
            }

            if (next == null)
            {
                UpdatePlayQueueVisuals();
                ResetTransportUiToIdle();
                TxtFooterStatus.Text = string.Format("待播队列已全部播完，已恢复为「{0}」", FormatDeckPlayModeName(_preQueueDeckPlayMode));
                return;
            }

            if (_autoPhase == AutoBroadcastPhase.PlayingProgramQueue || _autoActiveFolderPath.Length > 0)
            {
                CancelAutoBroadcastFlow(keepPlayingQueue: false);
            }
            if (_pflActiveSlot >= 0) StopPflPlayback();
            if (GetSelectedMixMode() == MixMode.MicOnly) SetMixMode(MixMode.MicAndMusic);

            int fadeInMs = (overrideFadeInMs >= 100)
                ? overrideFadeInMs
                : (useFadeIn ? GetSequentialFadeHalfMs() : 0);

            if (next.SlotIndex >= 0)
            {
                var slot = _settings.SongSlots[next.SlotIndex];
                PlaySlotImmediateCore(next.SlotIndex, Math.Max(0, slot.StartPositionMs), fadeInMs);
                UpdatePlayQueueVisuals();
                if (queueNowEmpty)
                {
                    TxtFooterStatus.Text = string.Format("队列最后一首：[{0:00}] {1}（已自动恢复「{2}」）",
                        next.SlotIndex + 1, slot.DisplayName, FormatDeckPlayModeName(_preQueueDeckPlayMode));
                }
                return;
            }

            bool loopFinal = queueNowEmpty && (_preQueueDeckPlayMode == 1);
            float fileGain = GetAuxTrackLoudnessGain(next.FilePath);
            string err;
            bool started = (fadeInMs >= 100)
                ? AudioEngineNative.DeckPlayFileTrimFadeIn(SpecialSlotQueueFile, next.FilePath, 0, 0, loopFinal, fileGain, fadeInMs, out err)
                : AudioEngineNative.DeckPlayFileTrim(SpecialSlotQueueFile, next.FilePath, 0, 0, loopFinal, fileGain, 0, out err);
            if (!started)
            {
                TxtFooterStatus.Text = string.Format("待播曲目「{0}」播放失败：{1}", next.DisplayName, err);
                UpdatePlayQueueVisuals();
                if (_playQueue.Count > 0) StartNextPlayQueueItem(useFadeIn: false);
                else ResetTransportUiToIdle();
                return;
            }

            _lastSpecialFilePath = next.FilePath;
            _activeQueueFilePath = next.FilePath;
            _activeQueueTrackName = next.DisplayName;
            _activeQueueFileDurMs = next.DurationMs > 0 ? next.DurationMs : AudioEngineNative.MMM_ProbeAudioDurationMs(next.FilePath);
            _activeQueueFileInstanceId++;
            _queueFileAdvancePending = true;
            _lastActiveSlot = -1;
            _lastDeckNativeSlot = SpecialSlotQueueFile;
            _wasSpecialSlotPlaying = true;
            _lastDeckPaused = false;
            _lastIsFadingOut = false;
            _lastDeckPosMs = 0;
            _lastDeckDurMs = _activeQueueFileDurMs;
            UpdatePadHighlights(-1, false, 0, 0);
            UpdateStopHotkeyLabel();
            UpdateSignalFlowDisplay();
            UpdatePlayQueueVisuals();
            TxtFooterStatus.Text = queueNowEmpty
                ? string.Format("队列最后一首：{0}（已自动恢复「{1}」）", next.DisplayName, FormatDeckPlayModeName(_preQueueDeckPlayMode))
                : string.Format("队列连播：{0}（剩余待播 {1} 首）", next.DisplayName, _playQueue.Count);
        }

        private void PlayQueueItemImmediately(int queueIdx)
        {
            if (queueIdx < 0 || queueIdx >= _playQueue.Count) return;
            if (!_isRunning)
            {
                TxtFooterStatus.Text = "调音台已停止，请先点击左下角「启动调音台」";
                return;
            }
            if (_isMasterMuted)
            {
                TxtFooterStatus.Text = "当前处于「紧急静音」状态，请先取消紧急静音再切歌";
                return;
            }

            if (_autoPhase == AutoBroadcastPhase.PlayingProgramQueue || _autoActiveFolderPath.Length > 0)
            {
                CancelAutoBroadcastFlow(keepPlayingQueue: false);
            }
            if (_pflActiveSlot >= 0) StopPflPlayback();

            var item = _playQueue[queueIdx];
            _playQueue.RemoveAt(queueIdx);

            int fadeHalfMs = GetSequentialFadeHalfMs();
            if (item.SlotIndex >= 0 && item.SlotIndex < _settings.SongSlots.Count)
            {
                if (_playQueue.Count == 0) RestorePreQueuePlayModeIfEmpty();
                var slot = _settings.SongSlots[item.SlotIndex];
                if (fadeHalfMs > 0 && HasAudibleOutgoingDeck())
                {
                    BeginSequentialTransition(new PendingDeckTransition
                    {
                        Kind = PendingTransitionKind.Slot,
                        SlotIndex = item.SlotIndex,
                        StartMs = Math.Max(0, slot.StartPositionMs),
                        FadeInMs = fadeHalfMs
                    }, fadeHalfMs, string.Format("[{0:00}] {1}", item.SlotIndex + 1, slot.DisplayName));
                }
                else
                {
                    ClearPendingTransition();
                    PlaySlotImmediateCore(item.SlotIndex, Math.Max(0, slot.StartPositionMs), 0);
                }
                UpdatePlayQueueVisuals();
                return;
            }

            // Re-insert at front without prematurely restoring base mode; StartNextPlayQueueItem handles mode restore on actual dequeue.
            _playQueue.Insert(0, item);
            if (fadeHalfMs > 0 && HasAudibleOutgoingDeck())
            {
                BeginSequentialTransition(new PendingDeckTransition
                {
                    Kind = PendingTransitionKind.PlayQueueNext,
                    FadeInMs = fadeHalfMs
                }, fadeHalfMs, item.DisplayName);
            }
            else
            {
                ClearPendingTransition();
                StartNextPlayQueueItem(useFadeIn: false);
            }
            UpdatePlayQueueVisuals();
        }

        private void UpdatePlayQueueVisuals()
        {
            int mode = GetSelectedDeckPlayMode();
            int count = _playQueue.Count;
            bool queueActive = (mode == 3 && count > 0);

            if (RbPlayQueue != null)
            {
                if (queueActive)
                {
                    RbPlayQueue.Content = string.Format("队列连播({0}) ▾", count);
                    RbPlayQueue.Opacity = 1.0;
                }
                else if (count > 0)
                {
                    RbPlayQueue.Content = string.Format("队列({0}) ▾", count);
                    RbPlayQueue.Opacity = 0.85;
                }
                else
                {
                    RbPlayQueue.Content = "队列连播";
                    RbPlayQueue.Opacity = 0.70;
                }
            }

            for (int i = 0; i < _padUis.Count; i++)
            {
                var ui = _padUis[i];
                if (ui.BtnQueue == null || ui.TxtQueue == null) continue;
                int qIdx = FindSlotInPlayQueue(i);
                if (qIdx >= 0)
                {
                    ui.BtnQueue.Background = BrushQueueLitBg;
                    ui.BtnQueue.BorderBrush = BrushQueueLitBorder;
                    ui.TxtQueue.Text = string.Format("排{0}", qIdx + 1);
                    ui.TxtQueue.Foreground = BrushQueueLitText;
                    ui.TxtQueue.FontWeight = FontWeights.Bold;
                }
                else
                {
                    ui.BtnQueue.ClearValue(System.Windows.Controls.Control.BackgroundProperty);
                    ui.BtnQueue.ClearValue(System.Windows.Controls.Control.BorderBrushProperty);
                    ui.TxtQueue.Text = "排队";
                    ui.TxtQueue.Foreground = BrushTextLight;
                    ui.TxtQueue.FontWeight = FontWeights.Medium;
                }
            }

            if (NextUpBadge != null && TxtNextUpBadge != null)
            {
                if (queueActive)
                {
                    var head = _playQueue[0];
                    TxtNextUpBadge.Text = head.SlotIndex >= 0
                        ? string.Format("下一首：{0:00} {1}", head.SlotIndex + 1, head.DisplayName)
                        : string.Format("下一首：{0}", head.DisplayName);
                    NextUpBadge.Visibility = Visibility.Visible;
                }
                else
                {
                    NextUpBadge.Visibility = Visibility.Collapsed;
                }
            }

            if (PlayQueuePopup != null && PlayQueuePopup.IsOpen)
            {
                RebuildPlayQueuePopupList();
            }
        }

        private void RebuildPlayQueuePopupList()
        {
            if (ListPlayQueuePopup == null || _isQueueDragging) return;
            if (TxtQueuePopupCount != null) TxtQueuePopupCount.Text = string.Format("{0} 首", _playQueue.Count);
            if (TxtQueueFallbackHint != null)
            {
                TxtQueueFallbackHint.Text = string.Format("上下拖动行可排序 · 队列播完自动恢复「{0}」，手动切其他歌保留队列",
                    FormatDeckPlayModeName(_preQueueDeckPlayMode));
            }
            if (TxtQueueNowPlaying != null)
            {
                if (_lastActiveSlot >= 0 && _lastActiveSlot < _settings.SongSlots.Count)
                    TxtQueueNowPlaying.Text = string.Format("当前：[{0:00}] {1}", _lastActiveSlot + 1, _settings.SongSlots[_lastActiveSlot].DisplayName);
                else if (_lastDeckNativeSlot == SpecialSlotQueueFile && !string.IsNullOrEmpty(_activeQueueTrackName))
                    TxtQueueNowPlaying.Text = "当前（队列文件）：" + _activeQueueTrackName;
                else if (_lastDeckNativeSlot == SpecialSlotFolderTrack && !string.IsNullOrEmpty(_autoActiveFolderTrackName))
                    TxtQueueNowPlaying.Text = "当前（节目单）：" + _autoActiveFolderTrackName;
                else
                    TxtQueueNowPlaying.Text = "当前未播放歌曲";
            }
            if (BtnQueueClear != null) BtnQueueClear.IsEnabled = _playQueue.Count > 0;
            if (BtnQueueSkipNext != null) BtnQueueSkipNext.IsEnabled = _playQueue.Count > 0;

            ListPlayQueuePopup.Children.Clear();
            if (_playQueue.Count == 0)
            {
                ListPlayQueuePopup.Children.Add(new TextBlock
                {
                    Text = "待播队列为空。\n点击歌槽「排队」按钮，或点上方「＋ 添加歌曲」即可自动进入「队列连播」。",
                    FontSize = 11.5,
                    Foreground = BrushTextMuted,
                    TextAlignment = TextAlignment.Center,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(12, 20, 12, 20)
                });
                return;
            }

            var btnStyle = (Style)FindResource("TactileGrayButton");
            for (int i = 0; i < _playQueue.Count; i++)
            {
                int rowIdx = i;
                var it = _playQueue[i];
                var row = new Border
                {
                    Background = BrushQueueRowBg,
                    BorderBrush = BrushQueueRowBorder,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(7),
                    Padding = new Thickness(7, 5, 6, 5),
                    Margin = new Thickness(0, 0, 0, i == _playQueue.Count - 1 ? 0 : 4)
                };
                var g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var ordBadge = new Border
                {
                    Background = i == 0 ? BrushQueueBadgeBg : BrushKeyCapBg,
                    BorderBrush = i == 0 ? BrushQueueBadgeBg : BrushKeyCapBorder,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(5, 1, 5, 1),
                    Margin = new Thickness(0, 0, 6, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                ordBadge.Child = new TextBlock
                {
                    Text = string.Format("下{0}", i + 1),
                    FontSize = 10,
                    FontWeight = FontWeights.Bold,
                    Foreground = i == 0 ? Brushes.White : BrushKeyCapText
                };
                Grid.SetColumn(ordBadge, 0);
                g.Children.Add(ordBadge);

                var srcBadge = new Border
                {
                    Background = it.SlotIndex >= 0 ? BrushQueueLitBg : BrushQueueRowFileBg,
                    BorderBrush = it.SlotIndex >= 0 ? BrushQueueLitBorder : BrushQueueRowFileBorder,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(5, 1, 5, 1),
                    Margin = new Thickness(0, 0, 7, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                srcBadge.Child = new TextBlock
                {
                    Text = it.SlotIndex >= 0 ? string.Format("{0:00}", it.SlotIndex + 1) : "文件",
                    FontSize = 10,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = it.SlotIndex >= 0 ? BrushQueueLitText : BrushQueueRowFileText
                };
                Grid.SetColumn(srcBadge, 1);
                g.Children.Add(srcBadge);

                var txtName = new TextBlock
                {
                    Text = it.DisplayName,
                    FontSize = 11.5,
                    FontWeight = i == 0 ? FontWeights.Bold : FontWeights.Medium,
                    Foreground = BrushTextLight,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis
                };
                Grid.SetColumn(txtName, 2);
                g.Children.Add(txtName);

                var ops = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
                if (it.DurationMs > 0)
                {
                    ops.Children.Add(new TextBlock
                    {
                        Text = FormatMs(it.DurationMs),
                        Style = (Style)FindResource("MonoNumText"),
                        FontSize = 10.5,
                        Foreground = BrushTextMuted,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(0, 0, 6, 0)
                    });
                }

                var btnNow = new System.Windows.Controls.Button { Content = "▶", Style = btnStyle, Width = 22, Height = 21, Padding = new Thickness(0), FontSize = 9.5, Margin = new Thickness(0, 0, 3, 0), ToolTip = "立刻播放此曲" };
                btnNow.Click += (s, e) => PlayQueueItemImmediately(rowIdx);
                var btnUp = new System.Windows.Controls.Button { Content = "↑", Style = btnStyle, Width = 22, Height = 21, Padding = new Thickness(0), FontSize = 10.5, Margin = new Thickness(0, 0, 3, 0), IsEnabled = rowIdx > 0, ToolTip = "上移一位" };
                btnUp.Click += (s, e) =>
                {
                    var tmp = _playQueue[rowIdx - 1];
                    _playQueue[rowIdx - 1] = _playQueue[rowIdx];
                    _playQueue[rowIdx] = tmp;
                    UpdatePlayQueueVisuals();
                };
                var btnDn = new System.Windows.Controls.Button { Content = "↓", Style = btnStyle, Width = 22, Height = 21, Padding = new Thickness(0), FontSize = 10.5, Margin = new Thickness(0, 0, 3, 0), IsEnabled = rowIdx < _playQueue.Count - 1, ToolTip = "下移一位" };
                btnDn.Click += (s, e) =>
                {
                    var tmp = _playQueue[rowIdx + 1];
                    _playQueue[rowIdx + 1] = _playQueue[rowIdx];
                    _playQueue[rowIdx] = tmp;
                    UpdatePlayQueueVisuals();
                };
                var btnDel = new System.Windows.Controls.Button { Content = "×", Style = btnStyle, Width = 22, Height = 21, Padding = new Thickness(0), FontSize = 11.5, Foreground = BrushIconDanger, ToolTip = "移出队列" };
                btnDel.Click += (s, e) =>
                {
                    if (rowIdx >= 0 && rowIdx < _playQueue.Count)
                    {
                        _playQueue.RemoveAt(rowIdx);
                        RestorePreQueuePlayModeIfEmpty();
                        UpdatePlayQueueVisuals();
                    }
                };
                ops.Children.Add(btnNow);
                ops.Children.Add(btnUp);
                ops.Children.Add(btnDn);
                ops.Children.Add(btnDel);
                Grid.SetColumn(ops, 3);
                g.Children.Add(ops);

                row.Child = g;
                row.Cursor = System.Windows.Input.Cursors.SizeNS;
                row.PreviewMouseLeftButtonDown += (s, e) =>
                {
                    if (IsClickInsideControl(e.OriginalSource as DependencyObject, row))
                    {
                        _queueDragSourceIdx = -1;
                        return;
                    }
                    _queueDragSourceIdx = rowIdx;
                    _queueDragStartPt = PlayQueueListHostGrid != null ? e.GetPosition(PlayQueueListHostGrid) : e.GetPosition(row);
                };
                ListPlayQueuePopup.Children.Add(row);
            }
        }

        private void SetPlayQueueTriggerHitTest(bool enabled)
        {
            if (RbPlayQueue != null) RbPlayQueue.IsHitTestVisible = enabled;
            if (NextUpBadge != null) NextUpBadge.IsHitTestVisible = enabled;
        }

        private void SetRoutingTriggerHitTest(bool enabled)
        {
            if (BtnToggleAudioRouting != null) BtnToggleAudioRouting.IsHitTestVisible = enabled;
        }

        private void SetHistoryTriggerHitTest(bool enabled)
        {
            if (BtnPlayHistory != null) BtnPlayHistory.IsHitTestVisible = enabled;
        }

        private void ScheduleRestorePopupTrigger(Action restoreAction, ref bool pendingOnMouseUp)
        {
            if (Mouse.LeftButton == MouseButtonState.Pressed)
            {
                pendingOnMouseUp = true;
            }
            else
            {
                pendingOnMouseUp = false;
                Dispatcher.BeginInvoke(restoreAction, DispatcherPriority.Input);
            }
        }

        private void OpenPlayQueuePopup()
        {
            if (PlayQueuePopup == null) return;
            CloseExtLoopbackGlassOverlay();
            if (PopupAudioRouting != null && PopupAudioRouting.IsOpen) PopupAudioRouting.IsOpen = false;
            if (PopupPlayHistory != null && PopupPlayHistory.IsOpen) PopupPlayHistory.IsOpen = false;
            RebuildPlayQueuePopupList();
            _restorePlayQueueTriggerOnMouseUp = false;
            SetPlayQueueTriggerHitTest(false);
            PlayQueuePopup.IsOpen = true;
        }

        private void TogglePlayQueuePopup()
        {
            if (PlayQueuePopup == null) return;
            if (PlayQueuePopup.IsOpen)
            {
                PlayQueuePopup.IsOpen = false;
                return;
            }
            OpenPlayQueuePopup();
        }

        private void PlayQueuePopup_Closed(object sender, EventArgs e)
        {
            if (_isQueueDragging) FinishQueueDrag(commit: false);
            else _queueDragSourceIdx = -1;
            ScheduleRestorePopupTrigger(() =>
            {
                if (PlayQueuePopup == null || !PlayQueuePopup.IsOpen)
                    SetPlayQueueTriggerHitTest(true);
            }, ref _restorePlayQueueTriggerOnMouseUp);
        }

        private void RbPlayQueue_Click(object sender, RoutedEventArgs e)
        {
            TogglePlayQueuePopup();
        }

        private void RbPlayQueue_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            OpenPlayQueuePopup();
        }

        private void NextUpBadge_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            TogglePlayQueuePopup();
        }

        private void BtnQueueAddFiles_Click(object sender, RoutedEventArgs e)
        {
            if (PlayQueuePopup != null) PlayQueuePopup.IsOpen = false;
            var dlg = new OpenFileDialog
            {
                Title = "添加歌曲到待播队列（可 Ctrl/Shift 多选）",
                Multiselect = true,
                Filter = "音频文件 (*.mp3;*.wav;*.flac;*.m4a;*.aac;*.wma;*.ogg;*.mp4)|*.mp3;*.wav;*.flac;*.m4a;*.aac;*.wma;*.ogg;*.mp4|所有文件 (*.*)|*.*"
            };
            if (dlg.ShowDialog(this) == true && dlg.FileNames != null && dlg.FileNames.Length > 0)
            {
                AddExternalFilesToPlayQueue(dlg.FileNames, insertFront: false);
                Dispatcher.BeginInvoke(new Action(OpenPlayQueuePopup), DispatcherPriority.Input);
            }
        }

        // =================== Drag-and-Drop Reordering (Main Pads + PlayQueue Popup) ===================

        private static int RemapMovedSlotIndex(int idx, int fromIdx, int toIdx)
        {
            if (idx < 0 || fromIdx < 0 || toIdx < 0 || fromIdx == toIdx) return idx;
            if (idx == fromIdx) return toIdx;
            if (fromIdx < toIdx && idx > fromIdx && idx <= toIdx) return idx - 1;
            if (fromIdx > toIdx && idx >= toIdx && idx < fromIdx) return idx + 1;
            return idx;
        }

        private void MoveSongSlotContent(int fromSlotIndex, int toSlotIndex)
        {
            if (_settings == null || _settings.SongSlots == null) return;
            int count = _settings.SongSlots.Count;
            if (fromSlotIndex < 0 || fromSlotIndex >= count || toSlotIndex < 0 || toSlotIndex >= count || fromSlotIndex == toSlotIndex)
                return;

            // Keep every hotkey strictly bound to its physical slot index (01~09 / custom keys)
            var hotkeyMods = new uint[count];
            var hotkeyVks = new uint[count];
            var hotkeyLabels = new string[count];
            var hotkeyDevIds = new string[count];
            var hotkeyDevLabels = new string[count];
            for (int i = 0; i < count; i++)
            {
                var s = _settings.SongSlots[i];
                hotkeyMods[i] = s.HotkeyModifiers;
                hotkeyVks[i] = s.HotkeyVk;
                hotkeyLabels[i] = s.HotkeyLabel;
                hotkeyDevIds[i] = s.HotkeyDeviceId;
                hotkeyDevLabels[i] = s.HotkeyDeviceLabel;
            }

            // Remap cached waveforms so pads redraw instantaneously with zero re-decode flicker
            var remappedWf = new Dictionary<int, byte[]>(_waveformCache.Count);
            foreach (var kv in _waveformCache)
            {
                int newIdx = RemapMovedSlotIndex(kv.Key, fromSlotIndex, toSlotIndex);
                remappedWf[newIdx] = kv.Value;
            }
            _waveformCache.Clear();
            foreach (var kv in remappedWf)
            {
                _waveformCache[kv.Key] = kv.Value;
            }

            // Move the song slot configuration object
            var movedSlot = _settings.SongSlots[fromSlotIndex];
            _settings.SongSlots.RemoveAt(fromSlotIndex);
            _settings.SongSlots.Insert(toSlotIndex, movedSlot);

            // Restore locked hotkeys onto each original slot index
            for (int i = 0; i < count; i++)
            {
                var s = _settings.SongSlots[i];
                s.HotkeyModifiers = hotkeyMods[i];
                s.HotkeyVk = hotkeyVks[i];
                s.HotkeyLabel = hotkeyLabels[i];
                s.HotkeyDeviceId = hotkeyDevIds[i];
                s.HotkeyDeviceLabel = hotkeyDevLabels[i];
            }

            // Seamlessly remap live native audio engine slot pointers
            AudioEngineNative.MMM_DeckRemapAfterSlotMoved(fromSlotIndex, toSlotIndex);
            AudioEngineNative.MMM_PflRemapAfterSlotMoved(fromSlotIndex, toSlotIndex);

            // Remap all managed slot indices
            if (_lastActiveSlot >= 0) _lastActiveSlot = RemapMovedSlotIndex(_lastActiveSlot, fromSlotIndex, toSlotIndex);
            if (_lastDeckNativeSlot >= 0) _lastDeckNativeSlot = RemapMovedSlotIndex(_lastDeckNativeSlot, fromSlotIndex, toSlotIndex);
            if (_pflActiveSlot >= 0) _pflActiveSlot = RemapMovedSlotIndex(_pflActiveSlot, fromSlotIndex, toSlotIndex);
            if (_lastPlayedSlot >= 0) _lastPlayedSlot = RemapMovedSlotIndex(_lastPlayedSlot, fromSlotIndex, toSlotIndex);
            _liveTrimPreviewSlot = -1;
            if (_eofNextSlotToPlay >= 0) _eofNextSlotToPlay = RemapMovedSlotIndex(_eofNextSlotToPlay, fromSlotIndex, toSlotIndex);
            if (_pendingTransition != null && _pendingTransition.Kind == PendingTransitionKind.Slot && _pendingTransition.SlotIndex >= 0)
            {
                _pendingTransition.SlotIndex = RemapMovedSlotIndex(_pendingTransition.SlotIndex, fromSlotIndex, toSlotIndex);
            }
            for (int i = 0; i < _playQueue.Count; i++)
            {
                if (_playQueue[i].SlotIndex >= 0)
                    _playQueue[i].SlotIndex = RemapMovedSlotIndex(_playQueue[i].SlotIndex, fromSlotIndex, toSlotIndex);
            }
            if (_settings.BroadcastSlotQueue != null)
            {
                for (int i = 0; i < _settings.BroadcastSlotQueue.Count; i++)
                {
                    if (_settings.BroadcastSlotQueue[i] >= 0)
                        _settings.BroadcastSlotQueue[i] = RemapMovedSlotIndex(_settings.BroadcastSlotQueue[i], fromSlotIndex, toSlotIndex);
                }
            }

            SaveSettings();
            if (_captureKind == HotkeyCaptureKind.Slot) EndHotkeyCapture();
            RebuildSongPads();
            RegisterHotkeysIfEnabled();
            UpdateSignalFlowDisplay();
            RefreshBroadcastAutoBarUi();

            string movedName = string.IsNullOrEmpty(movedSlot.DisplayName) ? "空槽位" : movedSlot.DisplayName;
            TxtFooterStatus.Text = string.Format("已将「{0}」从 [{1:00}] 移至 [{2:00}]（快捷键保持绑定原槽位）",
                movedName, fromSlotIndex + 1, toSlotIndex + 1);
        }

        private void EnsurePadDragAutoScrollTimer()
        {
            if (_padDragAutoScrollTimer != null) return;
            _padDragAutoScrollTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(18) };
            _padDragAutoScrollTimer.Tick += PadDragAutoScrollTimer_Tick;
        }

        private void PadDragAutoScrollTimer_Tick(object sender, EventArgs e)
        {
            if (!_isPadDragging || SongPadsHostGrid == null || SongPadsScrollViewer == null)
            {
                if (_padDragAutoScrollTimer != null) _padDragAutoScrollTimer.Stop();
                return;
            }
            System.Windows.Point pt = Mouse.GetPosition(SongPadsHostGrid);
            double hostH = SongPadsHostGrid.ActualHeight;
            if (hostH <= 1) return;

            const double edgeZone = 56.0;
            double delta = 0.0;
            if (pt.Y < edgeZone)
            {
                double t = Math.Min(2.2, (edgeZone - pt.Y) / edgeZone);
                delta = -(5.0 + 18.0 * t);
            }
            else if (pt.Y > hostH - edgeZone)
            {
                double t = Math.Min(2.2, (pt.Y - (hostH - edgeZone)) / edgeZone);
                delta = 5.0 + 18.0 * t;
            }

            if (Math.Abs(delta) > 0.1)
            {
                double cur = SongPadsScrollViewer.VerticalOffset;
                double next = Math.Max(0.0, Math.Min(SongPadsScrollViewer.ScrollableHeight, cur + delta));
                if (Math.Abs(next - cur) > 0.1)
                {
                    SongPadsScrollViewer.ScrollToVerticalOffset(next);
                }
            }
            UpdatePadDragVisual(pt);
        }

        private void BeginPadDrag(System.Windows.Point currentPt)
        {
            if (_padDragSourceSlot < 0 || _padDragSourceSlot >= _padUis.Count) return;
            if (SongPadsHostGrid == null || PadDragOverlay == null) return;

            _isPadDragging = true;
            _padDragTargetGapIdx = _padDragSourceSlot;
            _padDragTargetDestSlot = _padDragSourceSlot;

            if (_padUis[_padDragSourceSlot].RootBorder != null)
            {
                _padUis[_padDragSourceSlot].RootBorder.Opacity = 0.42;
            }
            PadDragOverlay.Visibility = Visibility.Visible;
            SongPadsHostGrid.CaptureMouse();
            EnsurePadDragAutoScrollTimer();
            _padDragAutoScrollTimer.Start();
            UpdatePadDragVisual(currentPt);
        }

        private void UpdatePadDragVisual(System.Windows.Point pt)
        {
            if (!_isPadDragging || SongPadsHostGrid == null || SongPadsScrollViewer == null) return;
            int count = _settings.SongSlots.Count;
            if (count <= 0 || _padDragSourceSlot < 0 || _padDragSourceSlot >= count) return;

            double hostH = SongPadsHostGrid.ActualHeight;
            double scrollY = SongPadsScrollViewer.VerticalOffset;
            double pitch = CurrentPadPitch;
            double contentY = pt.Y + scrollY;

            int gapIdx = (int)Math.Round(contentY / pitch);
            if (gapIdx < 0) gapIdx = 0;
            if (gapIdx > count) gapIdx = count;

            int destIdx = (gapIdx > _padDragSourceSlot) ? (gapIdx - 1) : gapIdx;
            if (destIdx < 0) destIdx = 0;
            if (destIdx >= count) destIdx = count - 1;

            _padDragTargetGapIdx = gapIdx;
            _padDragTargetDestSlot = destIdx;

            bool isNoop = (destIdx == _padDragSourceSlot);

            if (PadDragInsertLineHost != null && PadDragInsertLine != null && PadDragInsertTag != null && TxtPadDragInsertTag != null)
            {
                double lineContentY = (gapIdx == 0)
                    ? 2.0
                    : (gapIdx == count ? (count * pitch - PadGap - 2.0) : (gapIdx * pitch - PadGap * 0.5));
                double lineCenterY = lineContentY - scrollY;
                double lineTop = lineCenterY - 9.0;
                if (lineTop < 0) lineTop = 0;
                if (lineTop > hostH - 18.0) lineTop = Math.Max(0, hostH - 18.0);
                PadDragInsertLineHost.Margin = new Thickness(0, lineTop, 8, 0);
                PadDragInsertLine.Background = isNoop ? BrushDragNoopLine : BrushDragActiveLine;
                PadDragInsertTag.Background = isNoop ? BrushDragNoopTagBg : BrushDragActiveLine;
                TxtPadDragInsertTag.Text = isNoop
                    ? "当前位置"
                    : string.Format("插入 {0:00} 号位", destIdx + 1);
            }

            if (PadDragGhostCard != null && TxtPadDragGhost != null)
            {
                var srcSlot = _settings.SongSlots[_padDragSourceSlot];
                string srcName = string.IsNullOrEmpty(srcSlot.DisplayName) ? "空槽位" : srcSlot.DisplayName;
                if (srcName.Length > 20) srcName = srcName.Substring(0, 20) + "…";
                TxtPadDragGhost.Text = isNoop
                    ? string.Format("⇅ 拖动 [{0:00}] {1}", _padDragSourceSlot + 1, srcName)
                    : string.Format("⇅ [{0:00}] {1}  →  {2:00} 号位", _padDragSourceSlot + 1, srcName, destIdx + 1);
                double ghostY = pt.Y - 18.0;
                if (ghostY < 4) ghostY = 4;
                if (ghostY > hostH - 36) ghostY = Math.Max(4, hostH - 36);
                PadDragGhostCard.Margin = new Thickness(12, ghostY, 0, 0);
            }
        }

        private void FinishPadDrag(bool commit)
        {
            int src = _padDragSourceSlot;
            int dest = _padDragTargetDestSlot;
            bool wasDragging = _isPadDragging;

            _isPadDragging = false;
            _padDragSourceSlot = -1;
            _padDragTargetDestSlot = -1;
            _padDragTargetGapIdx = -1;

            if (_padDragAutoScrollTimer != null) _padDragAutoScrollTimer.Stop();
            if (PadDragOverlay != null) PadDragOverlay.Visibility = Visibility.Collapsed;
            if (src >= 0 && src < _padUis.Count && _padUis[src].RootBorder != null)
            {
                _padUis[src].RootBorder.Opacity = 1.0;
            }
            if (SongPadsHostGrid != null && SongPadsHostGrid.IsMouseCaptured)
            {
                SongPadsHostGrid.ReleaseMouseCapture();
            }

            if (!wasDragging) return;
            _padDragJustCompleted = true;

            if (commit && src >= 0 && dest >= 0 && src != dest &&
                src < _settings.SongSlots.Count && dest < _settings.SongSlots.Count)
            {
                MoveSongSlotContent(src, dest);
            }
            else
            {
                UpdateSongPadsViewportSnap();
            }
        }

        private void Window_PreviewMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
        {
            if (_padDragSourceSlot >= 0 && !_isPadDragging)
            {
                if (e.LeftButton != MouseButtonState.Pressed)
                {
                    _padDragSourceSlot = -1;
                    return;
                }
                if (SongPadsHostGrid != null)
                {
                    System.Windows.Point pt = e.GetPosition(SongPadsHostGrid);
                    if (Math.Abs(pt.Y - _padDragStartPt.Y) >= 7.0)
                    {
                        BeginPadDrag(pt);
                        e.Handled = true;
                    }
                }
            }
            else if (_isPadDragging && SongPadsHostGrid != null)
            {
                UpdatePadDragVisual(e.GetPosition(SongPadsHostGrid));
            }
        }

        private void Window_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (_isPadDragging)
            {
                FinishPadDrag(commit: true);
                e.Handled = true;
            }
            else
            {
                _padDragSourceSlot = -1;
            }

            if (_restorePlayQueueTriggerOnMouseUp)
            {
                _restorePlayQueueTriggerOnMouseUp = false;
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (PlayQueuePopup == null || !PlayQueuePopup.IsOpen)
                        SetPlayQueueTriggerHitTest(true);
                }), DispatcherPriority.Input);
            }
            if (_restoreRoutingTriggerOnMouseUp)
            {
                _restoreRoutingTriggerOnMouseUp = false;
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (PopupAudioRouting == null || !PopupAudioRouting.IsOpen)
                        SetRoutingTriggerHitTest(true);
                }), DispatcherPriority.Input);
            }
            if (_restoreHistoryTriggerOnMouseUp)
            {
                _restoreHistoryTriggerOnMouseUp = false;
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (PopupPlayHistory == null || !PopupPlayHistory.IsOpen)
                        SetHistoryTriggerHitTest(true);
                }), DispatcherPriority.Input);
            }
        }

        private void SongPadsHostGrid_PreviewMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
        {
            if (_isPadDragging && SongPadsHostGrid != null)
            {
                UpdatePadDragVisual(e.GetPosition(SongPadsHostGrid));
                e.Handled = true;
            }
        }

        private void SongPadsHostGrid_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (_isPadDragging)
            {
                FinishPadDrag(commit: true);
                e.Handled = true;
            }
        }

        private void SongPadsHostGrid_LostMouseCapture(object sender, System.Windows.Input.MouseEventArgs e)
        {
            if (_isPadDragging)
            {
                FinishPadDrag(commit: false);
            }
        }

        private void EnsureQueueDragAutoScrollTimer()
        {
            if (_queueDragAutoScrollTimer != null) return;
            _queueDragAutoScrollTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(18) };
            _queueDragAutoScrollTimer.Tick += QueueDragAutoScrollTimer_Tick;
        }

        private void QueueDragAutoScrollTimer_Tick(object sender, EventArgs e)
        {
            if (!_isQueueDragging || PlayQueueListHostGrid == null || PlayQueueScrollViewer == null)
            {
                if (_queueDragAutoScrollTimer != null) _queueDragAutoScrollTimer.Stop();
                return;
            }
            System.Windows.Point pt = Mouse.GetPosition(PlayQueueListHostGrid);
            double hostH = PlayQueueListHostGrid.ActualHeight;
            const double edgeZone = 36.0;
            double delta = 0.0;
            if (pt.Y < edgeZone)
            {
                double t = Math.Min(2.0, (edgeZone - pt.Y) / edgeZone);
                delta = -(4.0 + 12.0 * t);
            }
            else if (pt.Y > hostH - edgeZone)
            {
                double t = Math.Min(2.0, (pt.Y - (hostH - edgeZone)) / edgeZone);
                delta = 4.0 + 12.0 * t;
            }
            if (Math.Abs(delta) > 0.1)
            {
                double next = Math.Max(0.0, Math.Min(PlayQueueScrollViewer.ScrollableHeight, PlayQueueScrollViewer.VerticalOffset + delta));
                PlayQueueScrollViewer.ScrollToVerticalOffset(next);
            }
            UpdateQueueDragVisual(pt);
        }

        private void UpdateQueueDragVisual(System.Windows.Point pt)
        {
            if (!_isQueueDragging || ListPlayQueuePopup == null || QueuePopupDragLine == null || PlayQueueListHostGrid == null) return;
            int count = ListPlayQueuePopup.Children.Count;
            if (count == 0 || _queueDragSourceIdx < 0 || _queueDragSourceIdx >= count) return;

            int gapIdx = count;
            double lineY = 0;
            for (int i = 0; i < count; i++)
            {
                var child = ListPlayQueuePopup.Children[i] as FrameworkElement;
                if (child == null) continue;
                System.Windows.Point topLeft = child.TranslatePoint(new System.Windows.Point(0, 0), PlayQueueListHostGrid);
                double midY = topLeft.Y + child.ActualHeight * 0.5;
                if (pt.Y < midY)
                {
                    gapIdx = i;
                    lineY = topLeft.Y - 2.0;
                    break;
                }
                lineY = topLeft.Y + child.ActualHeight + 1.0;
            }

            int destIdx = (gapIdx > _queueDragSourceIdx) ? (gapIdx - 1) : gapIdx;
            if (destIdx < 0) destIdx = 0;
            if (destIdx >= count) destIdx = count - 1;
            _queueDragTargetGapIdx = gapIdx;
            _queueDragTargetDestIdx = destIdx;

            double hostH = PlayQueueListHostGrid.ActualHeight;
            if (lineY < 0) lineY = 0;
            if (lineY > hostH - 3.0) lineY = Math.Max(0, hostH - 3.0);
            QueuePopupDragLine.Margin = new Thickness(2, lineY, 6, 0);
            QueuePopupDragLine.Background = (destIdx == _queueDragSourceIdx) ? BrushDragNoopLine : BrushDragActiveLine;
            QueuePopupDragLine.Visibility = Visibility.Visible;
        }

        private void FinishQueueDrag(bool commit)
        {
            int src = _queueDragSourceIdx;
            int dest = _queueDragTargetDestIdx;
            bool wasDragging = _isQueueDragging;

            _isQueueDragging = false;
            _queueDragSourceIdx = -1;
            _queueDragTargetGapIdx = -1;
            _queueDragTargetDestIdx = -1;

            if (_queueDragAutoScrollTimer != null) _queueDragAutoScrollTimer.Stop();
            if (QueuePopupDragLine != null) QueuePopupDragLine.Visibility = Visibility.Collapsed;
            if (ListPlayQueuePopup != null && src >= 0 && src < ListPlayQueuePopup.Children.Count)
            {
                var el = ListPlayQueuePopup.Children[src] as FrameworkElement;
                if (el != null) el.Opacity = 1.0;
            }
            if (PlayQueueListHostGrid != null && PlayQueueListHostGrid.IsMouseCaptured)
            {
                PlayQueueListHostGrid.ReleaseMouseCapture();
            }

            if (wasDragging && commit && src >= 0 && dest >= 0 && src != dest &&
                src < _playQueue.Count && dest < _playQueue.Count)
            {
                var moved = _playQueue[src];
                _playQueue.RemoveAt(src);
                _playQueue.Insert(dest, moved);
                UpdatePlayQueueVisuals();
            }
            else if (wasDragging)
            {
                UpdatePlayQueueVisuals();
            }
        }

        private void PlayQueueListHostGrid_PreviewMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
        {
            if (PlayQueueListHostGrid == null) return;
            if (_queueDragSourceIdx >= 0 && !_isQueueDragging)
            {
                if (e.LeftButton != MouseButtonState.Pressed)
                {
                    _queueDragSourceIdx = -1;
                    return;
                }
                System.Windows.Point pt = e.GetPosition(PlayQueueListHostGrid);
                if (Math.Abs(pt.Y - _queueDragStartPt.Y) >= 6.0 && _playQueue.Count > 1)
                {
                    _isQueueDragging = true;
                    if (ListPlayQueuePopup != null && _queueDragSourceIdx < ListPlayQueuePopup.Children.Count)
                    {
                        var el = ListPlayQueuePopup.Children[_queueDragSourceIdx] as FrameworkElement;
                        if (el != null) el.Opacity = 0.45;
                    }
                    PlayQueueListHostGrid.CaptureMouse();
                    EnsureQueueDragAutoScrollTimer();
                    _queueDragAutoScrollTimer.Start();
                    UpdateQueueDragVisual(pt);
                    e.Handled = true;
                }
            }
            else if (_isQueueDragging)
            {
                UpdateQueueDragVisual(e.GetPosition(PlayQueueListHostGrid));
                e.Handled = true;
            }
        }

        private void PlayQueueListHostGrid_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (_isQueueDragging)
            {
                FinishQueueDrag(commit: true);
                e.Handled = true;
            }
            else
            {
                _queueDragSourceIdx = -1;
            }
        }

        private void PlayQueueListHostGrid_LostMouseCapture(object sender, System.Windows.Input.MouseEventArgs e)
        {
            if (_isQueueDragging)
            {
                FinishQueueDrag(commit: false);
            }
        }

        private void BtnQueueClear_Click(object sender, RoutedEventArgs e)
        {
            if (_playQueue.Count == 0) return;
            _playQueue.Clear();
            RestorePreQueuePlayModeIfEmpty();
            UpdatePlayQueueVisuals();
            TxtFooterStatus.Text = string.Format("已清空待播队列，并恢复为「{0}」", FormatDeckPlayModeName(_preQueueDeckPlayMode));
        }

        private void BtnQueueSkipNext_Click(object sender, RoutedEventArgs e)
        {
            if (_playQueue.Count == 0) return;
            PlayQueueItemImmediately(0);
        }

        private float GetAuxTrackLoudnessGain(string filePath, bool forceAnalyze = false)
        {
            if (!forceAnalyze && (ChkLoudnessNorm == null || ChkLoudnessNorm.IsChecked != true)) return 1.0f;
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath)) return 1.0f;
            try
            {
                var fi = new FileInfo(filePath);
                string key = filePath + "|" + fi.Length + "|" + fi.LastWriteTimeUtc.Ticks;
                lock (_auxLoudnessGainCache)
                {
                    float cached;
                    if (_auxLoudnessGainCache.TryGetValue(key, out cached)) return cached;
                }
                float lufs, gain, peak;
                if (AudioEngineNative.AnalyzeTrackLoudness(filePath, out lufs, out gain, out peak) && gain > 0.1f && gain <= 4.0f)
                {
                    lock (_auxLoudnessGainCache)
                    {
                        _auxLoudnessGainCache[key] = gain;
                    }
                    return gain;
                }
            }
            catch { }
            return 1.0f;
        }

        private void LoudnessNorm_Changed(object sender, RoutedEventArgs e)
        {
            if (_isInitializing) return;
            bool on = ChkLoudnessNorm.IsChecked == true;
            if (_lastActiveSlot >= 0 && _lastActiveSlot < _settings.SongSlots.Count)
            {
                var slot = _settings.SongSlots[_lastActiveSlot];
                AudioEngineNative.MMM_DeckSetTrackGain(on && slot.LoudnessGain > 0.1f ? slot.LoudnessGain : 1.0f);
            }
            else if ((_lastDeckNativeSlot == SpecialSlotTimeSignal || _lastDeckNativeSlot == SpecialSlotFolderTrack || _lastDeckNativeSlot == SpecialSlotQueueFile) &&
                     !string.IsNullOrEmpty(_lastSpecialFilePath))
            {
                AudioEngineNative.MMM_DeckSetTrackGain(on ? GetAuxTrackLoudnessGain(_lastSpecialFilePath) : 1.0f);
            }
            if (_pflActiveSlot >= 0)
            {
                AudioEngineNative.MMM_PflSetGain(ComputePflHeadphoneGain(_pflActiveSlot));
            }
            SaveSettings();
            TxtFooterStatus.Text = on
                ? "已开启「响度统一」（目标 -14 LUFS，歌曲/六声报时/语音/片花自动对齐）"
                : "已关闭「响度统一」（按原始音量输出）";
        }

        private void CrossfadeOption_Changed(object sender, RoutedEventArgs e)
        {
            if (_isInitializing) return;
            bool on = ChkCrossfade.IsChecked == true;
            if (SldCrossfadeSec != null)
            {
                SldCrossfadeSec.IsEnabled = on;
                SldCrossfadeSec.Opacity = on ? 1.0 : 0.45;
            }
            SaveSettings();
            double halfSec = Math.Max(0.3, SldCrossfadeSec.Value * 0.5);
            TxtFooterStatus.Text = on
                ? string.Format("已开启「淡出再淡入」（旧歌淡出 {0:0.0}秒 → 换气 → 新歌淡入 {0:0.0}秒，绝不混叠）", halfSec, halfSec)
                : "已关闭「淡出再淡入」（直接切歌）";
        }

        private void CrossfadeSec_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (TxtCrossfadeSec != null) TxtCrossfadeSec.Text = string.Format("{0:0.0}秒", e.NewValue);
            if (_isInitializing) return;
            SaveSettings();
        }

        private void UpdatePadHighlights(int activeSlot, bool isPaused, int posMs, int durMs)
        {
            if (_liveTrimPreviewSlot >= 0 && !IsSlotTrimDragging(_liveTrimPreviewSlot))
            {
                _liveTrimPreviewSlot = -1;
            }
            for (int i = 0; i < _padUis.Count; i++)
            {
                var ui = _padUis[i];
                var slot = _settings.SongSlots[i];
                bool hasFile = !string.IsNullOrEmpty(slot.FilePath) && File.Exists(slot.FilePath);
                int colorIdx = i % PadAccentBrushes.Length;
                SolidColorBrush idleStrip = hasFile ? PadIdleStripBrushes[colorIdx] : BrushPadEmptyStrip;
                SolidColorBrush idleBorder = hasFile ? PadIdleBorderBrushes[colorIdx] : BrushPadIdleBorder;
                SolidColorBrush idleBg = hasFile ? PadIdleBgBrushes[colorIdx] : BrushPadIdleBg;
                int effectiveDur = (i == activeSlot && durMs > 0) ? durMs : slot.DurationMs;

                if (i == activeSlot)
                {
                    ui.RootBorder.BorderThickness = new Thickness(2);
                    ui.RootBorder.Padding = new Thickness(0);
                    if (ui.AccentStripCol != null) ui.AccentStripCol.Width = new GridLength(0);

                    if (isPaused || _lastDeckDuckAutoPaused)
                    {
                        ui.RootBorder.Background = BrushPadPauseBg;
                        ui.RootBorder.BorderBrush = BrushPadPauseBorder;
                        if (ui.TopGlassRim != null) ui.TopGlassRim.Visibility = Visibility.Collapsed;
                        if (ui.AccentStrip != null) ui.AccentStrip.Background = BrushPadPauseBorder;
                        if (ui.IndexBadge != null)
                        {
                            ui.IndexBadge.Background = BrushPadPauseBorder;
                            ui.IndexBadge.BorderBrush = BrushPadPauseBorder;
                        }
                        if (ui.TxtIndex != null) ui.TxtIndex.Foreground = Brushes.White;
                        if (ui.IndexBadgeGlow != null)
                        {
                            ui.IndexBadgeGlow.Background = BrushLampAmberGlow;
                            ui.IndexBadgeGlow.Opacity = 0.78;
                            ui.IndexBadgeGlow.Visibility = Visibility.Visible;
                        }
                        if (ui.KeyBadge != null && (_captureKind != HotkeyCaptureKind.Slot || _capturingHotkeySlot != i))
                        {
                            ui.KeyBadge.Background = BrushKeyCapBg;
                            ui.KeyBadge.BorderBrush = BrushKeyCapBorder;
                            if (ui.TxtKey != null) ui.TxtKey.Foreground = BrushKeyCapText;
                        }
                        if (ui.LiveStatusBadge != null)
                        {
                            ui.LiveStatusBadge.Visibility = Visibility.Visible;
                            ui.LiveStatusBadge.Background = BrushPadPauseBorder;
                        }
                        if (ui.LiveStatusDot != null) ui.LiveStatusDot.Visibility = Visibility.Visible;
                        if (ui.TxtLiveStatusBadge != null) ui.TxtLiveStatusBadge.Text = isPaused ? "已暂停" : "闪避暂停";
                        if (ui.TxtTitle != null)
                        {
                            ui.TxtTitle.Foreground = BrushPadPauseTitle;
                            ui.TxtTitle.FontWeight = FontWeights.Bold;
                            ui.TxtTitle.FontSize = 13.5;
                        }
                        if (ui.TxtSubtitle != null) ui.TxtSubtitle.Foreground = BrushTextMuted;
                        if (ui.OledCapsule != null)
                        {
                            ui.OledCapsule.Background = BrushOledCapsulePlayBg;
                            ui.OledCapsule.BorderBrush = BrushOledBorderPause;
                            ui.OledCapsule.BorderThickness = new Thickness(1);
                        }
                        ui.TxtPlayState.Text = isPaused ? "⏸ 已暂停 · 点上半区继续" : "⏸ 闪避自动暂停 · 说完淡入续播";
                        ui.TxtPlayState.Foreground = BrushTextPause;
                    }
                    else
                    {
                        ui.RootBorder.Background = BrushPadActivePlayBg;
                        ui.RootBorder.BorderBrush = BrushPadActivePlayBorder;
                        if (ui.TopGlassRim != null) ui.TopGlassRim.Visibility = Visibility.Collapsed;
                        if (ui.AccentStrip != null) ui.AccentStrip.Background = BrushPadActivePlayBorder;
                        if (ui.IndexBadge != null)
                        {
                            ui.IndexBadge.Background = BrushPadActivePlayBorder;
                            ui.IndexBadge.BorderBrush = BrushPadActivePlayBorder;
                        }
                        if (ui.TxtIndex != null) ui.TxtIndex.Foreground = Brushes.White;
                        if (ui.IndexBadgeGlow != null)
                        {
                            ui.IndexBadgeGlow.Background = BrushPadActivePlayBorder;
                            ui.IndexBadgeGlow.Opacity = 0.65;
                            ui.IndexBadgeGlow.Visibility = Visibility.Visible;
                        }
                        if (ui.KeyBadge != null && (_captureKind != HotkeyCaptureKind.Slot || _capturingHotkeySlot != i))
                        {
                            ui.KeyBadge.Background = BrushPadActiveKeyBg;
                            ui.KeyBadge.BorderBrush = BrushPadActiveKeyBorder;
                            if (ui.TxtKey != null) ui.TxtKey.Foreground = BrushPadActiveKeyText;
                        }
                        if (ui.LiveStatusBadge != null)
                        {
                            ui.LiveStatusBadge.Visibility = Visibility.Visible;
                            ui.LiveStatusBadge.Background = BrushPadActivePlayBorder;
                        }
                        if (ui.LiveStatusDot != null) ui.LiveStatusDot.Visibility = Visibility.Visible;
                        if (ui.TxtLiveStatusBadge != null) ui.TxtLiveStatusBadge.Text = "播放中 · ON AIR";
                        if (ui.TxtTitle != null)
                        {
                            ui.TxtTitle.Foreground = BrushPadActiveTitle;
                            ui.TxtTitle.FontWeight = FontWeights.Bold;
                            ui.TxtTitle.FontSize = 13.5;
                        }
                        if (ui.TxtSubtitle != null) ui.TxtSubtitle.Foreground = BrushPadActivePlaySub;
                        if (ui.OledCapsule != null)
                        {
                            ui.OledCapsule.Background = BrushOledCapsulePlayBg;
                            ui.OledCapsule.BorderBrush = BrushOledBorderPlay;
                            ui.OledCapsule.BorderThickness = new Thickness(1);
                        }
                        ui.TxtPlayState.Text = "▶ 正在播放 · 点上半区暂停";
                        ui.TxtPlayState.Foreground = BrushPadActivePlayState;
                    }

                    bool isTrimmed = slot.StartPositionMs > 0 || (slot.EndPositionMs > 0 && effectiveDur > 0 && slot.EndPositionMs < effectiveDur - 50);
                    if (!ui.Waveform.IsDragging && !ui.Waveform.IsTrimDragging)
                    {
                        ui.TxtCurTime.Text = FormatMs(posMs);
                        ui.TxtCurTime.Foreground = (isPaused || _lastDeckDuckAutoPaused) ? BrushPadTimePause : BrushPadTimePlay;
                        ui.TxtTotalTime.Text = FormatMs(GetEffectiveDurationMs(slot, effectiveDur));
                        ui.TxtTotalTime.Foreground = isTrimmed ? BrushPadTimePlay : ((isPaused || _lastDeckDuckAutoPaused) ? BrushPadTimePause : BrushPadActivePlaySub);
                    }
                    double pRatio = effectiveDur > 0 ? (double)posMs / effectiveDur : 0.0;
                    bool hasLiveTrim = (_liveTrimPreviewSlot == i && IsSlotTrimDragging(i));
                    double cRatio = hasLiveTrim ? _liveTrimPreviewStartRatio : (effectiveDur > 0 ? (double)slot.StartPositionMs / effectiveDur : 0.0);
                    double iRatio = effectiveDur > 0 ? (double)slot.IntroEndMs / effectiveDur : 0.0;
                    double eRatio = hasLiveTrim ? _liveTrimPreviewEndRatio : GetTrimEndRatio(slot, effectiveDur);
                    if (!ui.Waveform.IsTrimDragging)
                        ui.Waveform.SetState(pRatio, cRatio, true, isPaused, false, iRatio, eRatio);
                }
                else if (i == _pflActiveSlot)
                {
                    ui.RootBorder.BorderThickness = new Thickness(2);
                    ui.RootBorder.Padding = new Thickness(0);
                    if (ui.AccentStripCol != null) ui.AccentStripCol.Width = new GridLength(0);

                    if (ui.IndexBadge != null)
                    {
                        ui.IndexBadge.Background = BrushPadPflBorder;
                        ui.IndexBadge.BorderBrush = BrushPadPflBorder;
                    }
                    if (ui.TxtIndex != null) ui.TxtIndex.Foreground = Brushes.White;
                    if (ui.IndexBadgeGlow != null)
                    {
                        ui.IndexBadgeGlow.Background = BrushLampAmberGlow;
                        ui.IndexBadgeGlow.Opacity = 0.72;
                        ui.IndexBadgeGlow.Visibility = Visibility.Visible;
                    }
                    if (ui.LiveStatusBadge != null)
                    {
                        ui.LiveStatusBadge.Visibility = Visibility.Visible;
                        ui.LiveStatusBadge.Background = BrushPadPflBorder;
                    }
                    if (ui.LiveStatusDot != null) ui.LiveStatusDot.Visibility = Visibility.Visible;
                    if (ui.TxtLiveStatusBadge != null) ui.TxtLiveStatusBadge.Text = "耳机预听";
                    if (ui.TxtTitle != null)
                    {
                        ui.TxtTitle.Foreground = BrushPadPflTitle;
                        ui.TxtTitle.FontWeight = FontWeights.Bold;
                        ui.TxtTitle.FontSize = 13.5;
                    }
                    ui.RootBorder.Background = BrushPadPflBg;
                    ui.RootBorder.BorderBrush = BrushPadPflBorder;
                    if (ui.TopGlassRim != null) ui.TopGlassRim.Visibility = Visibility.Collapsed;
                    if (ui.AccentStrip != null) ui.AccentStrip.Background = BrushPadPflBorder;
                    if (ui.KeyBadge != null && (_captureKind != HotkeyCaptureKind.Slot || _capturingHotkeySlot != i))
                    {
                        ui.KeyBadge.Background = BrushKeyCapBg;
                        ui.KeyBadge.BorderBrush = BrushKeyCapBorder;
                        if (ui.TxtKey != null) ui.TxtKey.Foreground = BrushKeyCapText;
                    }
                    if (ui.TxtSubtitle != null) ui.TxtSubtitle.Foreground = BrushTextMuted;
                    if (ui.OledCapsule != null)
                    {
                        ui.OledCapsule.Background = BrushOledCapsulePlayBg;
                        ui.OledCapsule.BorderBrush = BrushOledBorderPfl;
                        ui.OledCapsule.BorderThickness = new Thickness(1);
                    }
                    ui.TxtPlayState.Text = "耳机预听中 · 拖动进度条仅自己听（不播给观众）";
                    ui.TxtPlayState.Foreground = BrushPadPflTitle;

                    bool isTrimmed = slot.StartPositionMs > 0 || (slot.EndPositionMs > 0 && slot.DurationMs > 0 && slot.EndPositionMs < slot.DurationMs - 50);
                    if (!ui.Waveform.IsDragging && !ui.Waveform.IsTrimDragging)
                    {
                        ui.TxtCurTime.Text = FormatMs(_lastPflPosMs);
                        ui.TxtCurTime.Foreground = BrushPadTimePfl;
                        ui.TxtTotalTime.Text = FormatMs(GetEffectiveDurationMs(slot, slot.DurationMs));
                        ui.TxtTotalTime.Foreground = isTrimmed ? BrushPadTimePlay : BrushPadTimePfl;
                    }
                    double pRatio = slot.DurationMs > 0 ? (double)_lastPflPosMs / slot.DurationMs : 0.0;
                    bool hasLiveTrim = (_liveTrimPreviewSlot == i && IsSlotTrimDragging(i));
                    double cRatio = hasLiveTrim ? _liveTrimPreviewStartRatio : (slot.DurationMs > 0 ? (double)slot.StartPositionMs / slot.DurationMs : 0.0);
                    double iRatio = slot.DurationMs > 0 ? (double)slot.IntroEndMs / slot.DurationMs : 0.0;
                    double eRatio = hasLiveTrim ? _liveTrimPreviewEndRatio : GetTrimEndRatio(slot, slot.DurationMs);
                    if (!ui.Waveform.IsTrimDragging)
                        ui.Waveform.SetState(pRatio, cRatio, false, false, true, iRatio, eRatio);
                }
                else
                {
                    ui.RootBorder.BorderThickness = new Thickness(1);
                    ui.RootBorder.Padding = new Thickness(1);
                    if (ui.AccentStripCol != null) ui.AccentStripCol.Width = new GridLength(0);

                    if (ui.IndexBadge != null)
                    {
                        ui.IndexBadge.Background = BrushSlotIdleBadgeBg;
                        ui.IndexBadge.BorderBrush = BrushSlotIdleBadgeBorder;
                    }
                    if (ui.TxtIndex != null) ui.TxtIndex.Foreground = hasFile ? BrushSlotIdleBadgeText : BrushTextIdle;
                    if (ui.IndexBadgeGlow != null)
                    {
                        ui.IndexBadgeGlow.Opacity = 0.0;
                        ui.IndexBadgeGlow.Visibility = Visibility.Collapsed;
                    }
                    if (ui.LiveStatusBadge != null) ui.LiveStatusBadge.Visibility = Visibility.Collapsed;
                    if (ui.TxtTitle != null)
                    {
                        ui.TxtTitle.Foreground = hasFile ? BrushTextLight : BrushTextMuted;
                        ui.TxtTitle.FontWeight = hasFile ? FontWeights.SemiBold : FontWeights.Normal;
                        ui.TxtTitle.FontSize = 13.0;
                    }
                    if (ui.TopGlassRim != null) ui.TopGlassRim.Visibility = Visibility.Collapsed;
                    if (ui.KeyBadge != null && (_captureKind != HotkeyCaptureKind.Slot || _capturingHotkeySlot != i))
                    {
                        ui.KeyBadge.Background = BrushKeyCapBg;
                        ui.KeyBadge.BorderBrush = BrushKeyCapBorder;
                        if (ui.TxtKey != null) ui.TxtKey.Foreground = BrushKeyCapText;
                    }
                    if (ui.TxtSubtitle != null) ui.TxtSubtitle.Foreground = BrushTextMuted;
                    if (ui.OledCapsule != null)
                    {
                        ui.OledCapsule.Background = BrushOledCapsuleIdleBg;
                        ui.OledCapsule.BorderBrush = BrushOledBorderIdle;
                        ui.OledCapsule.BorderThickness = new Thickness(1);
                    }

                    ui.RootBorder.Background = idleBg;
                    ui.RootBorder.BorderBrush = idleBorder;
                    if (ui.AccentStrip != null) ui.AccentStrip.Background = idleStrip;
                    ui.TxtPlayState.Text = hasFile
                        ? (slot.StartPositionMs > 0 ? "就绪 · 点上半区从起点播放 · 拖动可排序" : "就绪 · 点击上半区播放/暂停 · 拖动可排序")
                        : "支持 MP3 / WAV / FLAC / M4A / AAC";
                    ui.TxtPlayState.Foreground = BrushTextIdle;

                    bool isTrimmed = slot.StartPositionMs > 0 || (slot.EndPositionMs > 0 && slot.DurationMs > 0 && slot.EndPositionMs < slot.DurationMs - 50);
                    if (!ui.Waveform.IsDragging && !ui.Waveform.IsTrimDragging)
                    {
                        ui.TxtCurTime.Text = FormatMs(slot.StartPositionMs);
                        ui.TxtCurTime.Foreground = slot.StartPositionMs > 0 ? BrushPadTimeCue : BrushPadTimeIdle;
                        ui.TxtTotalTime.Text = FormatMs(GetEffectiveDurationMs(slot, slot.DurationMs));
                        ui.TxtTotalTime.Foreground = isTrimmed ? BrushPadTimePlay : BrushPadTimeIdle;
                    }
                    bool hasLiveTrim = (_liveTrimPreviewSlot == i && IsSlotTrimDragging(i));
                    double cRatio = hasLiveTrim ? _liveTrimPreviewStartRatio : (slot.DurationMs > 0 ? (double)slot.StartPositionMs / slot.DurationMs : 0.0);
                    double iRatio = slot.DurationMs > 0 ? (double)slot.IntroEndMs / slot.DurationMs : 0.0;
                    double eRatio = hasLiveTrim ? _liveTrimPreviewEndRatio : GetTrimEndRatio(slot, slot.DurationMs);
                    if (!ui.Waveform.IsTrimDragging)
                        ui.Waveform.SetState(cRatio, cRatio, false, false, false, iRatio, eRatio);
                }
            }
        }

        private static string FormatMs(int ms)
        {
            if (ms < 0) ms = 0;
            int totalSec = ms / 1000;
            return string.Format("{0:00}:{1:00}", totalSec / 60, totalSec % 60);
        }

        // =================== Devices & Mixing ===================

        private DeviceItem FindCableOutputDevice()
        {
            return _micDevices.FirstOrDefault(d => d.IsVirtualCable && d.Name.IndexOf("CABLE Output", StringComparison.OrdinalIgnoreCase) >= 0)
                   ?? _micDevices.FirstOrDefault(d => d.IsVirtualCable);
        }

        private void SnapshotOriginalPhysicalMic()
        {
            var curDefMic = _micDevices.FirstOrDefault(d => d.IsDefault && !d.IsVirtualCable);
            if (curDefMic != null)
            {
                _originalDefaultMicId = curDefMic.Id;
                _originalDefaultMicName = curDefMic.Name;
                if (_settings != null)
                {
                    _settings.SavedPhysicalMicId = curDefMic.Id;
                    _settings.SavedPhysicalMicName = curDefMic.Name;
                    _settings.Save();
                }
                return;
            }
            DeviceItem fallback = null;
            string guardOrigId = MicGuardHelper.ReadSavedOriginalMicId();
            if (!string.IsNullOrEmpty(guardOrigId))
                fallback = _micDevices.FirstOrDefault(d => d.Id == guardOrigId && !d.IsVirtualCable);
            if (fallback == null && _settings != null && !string.IsNullOrEmpty(_settings.SavedPhysicalMicId))
                fallback = _micDevices.FirstOrDefault(d => d.Id == _settings.SavedPhysicalMicId && !d.IsVirtualCable);
            if (fallback == null) fallback = CmbMicDevice.SelectedItem as DeviceItem;
            if (fallback != null && fallback.IsVirtualCable) fallback = _micDevices.FirstOrDefault(d => !d.IsVirtualCable);
            if (fallback != null)
            {
                _originalDefaultMicId = fallback.Id;
                _originalDefaultMicName = fallback.Name;
            }
        }

        private string GetDisplayOriginalMicName()
        {
            if (!string.IsNullOrEmpty(_originalDefaultMicName)) return _originalDefaultMicName;
            if (_settings != null && !string.IsNullOrEmpty(_settings.SavedPhysicalMicName)) return _settings.SavedPhysicalMicName;
            var sel = CmbMicDevice.SelectedItem as DeviceItem;
            if (sel != null && !sel.IsVirtualCable) return sel.Name;
            return "原物理麦克风";
        }

        private bool TakeOverDefaultMicForCable(bool force = false)
        {
            if (!force && ChkAutoSwitchMic.IsChecked != true) return false;
            var outDev = CmbOutputDevice.SelectedItem as DeviceItem;
            if (outDev == null || !outDev.IsVirtualCable) return false;
            var cableOut = FindCableOutputDevice();
            if (cableOut == null) return false;

            SnapshotOriginalPhysicalMic();
            bool ok = AudioEngineNative.SetDefaultDevice(cableOut.Id);
            string actualDef = AudioEngineNative.GetDefaultDeviceId(true);
            bool actuallySwitched = ok && string.Equals(actualDef, cableOut.Id, StringComparison.OrdinalIgnoreCase);
            _lastObservedDefaultMicId = actualDef ?? string.Empty;

            if (actuallySwitched)
            {
                _weSwitchedDefaultMic = true;
                MicGuardHelper.Arm(_originalDefaultMicId);
                RefreshDevices();
                string orig = GetDisplayOriginalMicName();
                ShowToast("Windows 系统默认输入已切为 CABLE Output",
                    string.Format("软件仍采「{0}」+ 音乐送入 CABLE；退出后系统输入自动切回原麦", orig), true);
            }
            else
            {
                _weSwitchedDefaultMic = false;
                RefreshDevices();
                ShowToast("系统默认输入切换未生效",
                    "请检查 Windows 声音设置 → 输入，或点击横幅「切为 CABLE」重试", false);
            }
            return actuallySwitched;
        }

        public bool RestoreDefaultMicIfTakenOver()
        {
            string targetId = _originalDefaultMicId;
            if (string.IsNullOrEmpty(targetId) && _settings != null) targetId = _settings.SavedPhysicalMicId;

            if (!_weSwitchedDefaultMic)
            {
                if (_isRunning) return false;
                var curDef = AudioEngineNative.GetDefaultDeviceId(true);
                if (!_micDevices.Any(d => d.IsVirtualCable && d.Id == curDef))
                {
                    MicGuardHelper.Disarm();
                    return false;
                }
            }
            if (string.IsNullOrEmpty(targetId))
            {
                var first = _micDevices.FirstOrDefault(d => !d.IsVirtualCable);
                if (first != null) targetId = first.Id;
            }
            if (string.IsNullOrEmpty(targetId)) return false;

            bool ok = AudioEngineNative.SetDefaultDevice(targetId);
            if (ok)
            {
                _weSwitchedDefaultMic = false;
                MicGuardHelper.Disarm();
            }
            return ok;
        }

        private void RefreshDevices()
        {
            bool prev = _isInitializing;
            _isInitializing = true;

            var prevMicId = (CmbMicDevice.SelectedItem as DeviceItem)?.Id ?? _settings.MicDeviceId;
            var prevOutId = (CmbOutputDevice.SelectedItem as DeviceItem)?.Id ?? _settings.OutputDeviceId;
            var prevMonId = (CmbMonitorDevice.SelectedItem as DeviceItem)?.Id ?? _settings.MonitorDeviceId;
            var prevLbId = (CmbLoopbackDevice.SelectedItem as DeviceItem)?.Id ?? _settings.LoopbackDeviceId;

            _micDevices = AudioEngineNative.EnumDevices(true);
            _renderDevices = AudioEngineNative.EnumDevices(false);

            _monitorDevices = new List<DeviceItem> { new DeviceItem { Id = string.Empty, Name = "不监听（仅输出到麦克风）" } };
            _monitorDevices.AddRange(_renderDevices.Where(d => !d.IsVirtualCable));

            CmbMicDevice.ItemsSource = _micDevices;
            CmbOutputDevice.ItemsSource = _renderDevices;
            CmbMonitorDevice.ItemsSource = _monitorDevices;
            CmbLoopbackDevice.ItemsSource = _renderDevices;

            CmbMicDevice.SelectedItem = _micDevices.FirstOrDefault(d => d.Id == prevMicId && !d.IsVirtualCable)
                                        ?? _micDevices.FirstOrDefault(d => d.IsDefault && !d.IsVirtualCable)
                                        ?? _micDevices.FirstOrDefault(d => !d.IsVirtualCable)
                                        ?? _micDevices.FirstOrDefault();

            CmbOutputDevice.SelectedItem = _renderDevices.FirstOrDefault(d => d.Id == prevOutId)
                                           ?? _renderDevices.FirstOrDefault(d => d.IsVirtualCable && d.Name.IndexOf("16ch", StringComparison.OrdinalIgnoreCase) < 0)
                                           ?? _renderDevices.FirstOrDefault(d => d.IsVirtualCable)
                                           ?? _renderDevices.FirstOrDefault();

            CmbMonitorDevice.SelectedItem = _monitorDevices.FirstOrDefault(d => d.Id == prevMonId)
                                            ?? _monitorDevices.FirstOrDefault(d => !string.IsNullOrEmpty(d.Id) && (d.Name.Contains("耳机") || d.Name.IndexOf("Headset", StringComparison.OrdinalIgnoreCase) >= 0 || d.Name.IndexOf("Headphone", StringComparison.OrdinalIgnoreCase) >= 0))
                                            ?? _monitorDevices.FirstOrDefault(d => d.IsDefault)
                                            ?? _monitorDevices.FirstOrDefault(d => !string.IsNullOrEmpty(d.Id))
                                            ?? _monitorDevices.FirstOrDefault();

            CmbLoopbackDevice.SelectedItem = _renderDevices.FirstOrDefault(d => d.Id == prevLbId)
                                             ?? _renderDevices.FirstOrDefault(d => d.IsDefault && !d.IsVirtualCable)
                                             ?? _renderDevices.FirstOrDefault(d => !d.IsVirtualCable)
                                             ?? _renderDevices.FirstOrDefault();

            var curDefMic = _micDevices.FirstOrDefault(d => d.IsDefault);
            _lastObservedDefaultMicId = curDefMic != null ? curDefMic.Id : AudioEngineNative.GetDefaultDeviceId(true);
            UpdateNoticeBanner();
            _isInitializing = prev;
            UpdateSignalFlowDisplay();
        }

        private void UpdateNoticeBanner()
        {
            if (!_renderDevices.Any(d => d.IsVirtualCable))
            {
                ApplyBannerTheme(false);
                _noticeAction = NoticeActionKind.InstallVbCable;
                TxtNoticeTitle.Text = "尚未安装内置虚拟声卡（VB-Cable）";
                TxtNoticeDesc.Text = "VB-Cable 为 VB-Audio 闭源软件（vb-audio.com/Cable），点右侧可自动安装并保护原默认设备。";
                BtnNoticeAction.Content = "自动安装";
                BannerNoticeWrap.Visibility = Visibility.Visible;
                return;
            }

            bool defRenderCable = _renderDevices.Any(d => d.IsDefault && d.IsVirtualCable);
            bool defCaptureCable = _micDevices.Any(d => d.IsDefault && d.IsVirtualCable);
            var outSel = CmbOutputDevice.SelectedItem as DeviceItem;
            bool outIsVirtualCable = outSel != null && outSel.IsVirtualCable;

            if (_isRunning && defCaptureCable && !defRenderCable)
            {
                ApplyBannerTheme(true);
                _noticeAction = NoticeActionKind.RestoreMicOnly;
                TxtNoticeTitle.Text = "✓ 系统默认输入已切为 CABLE Output（退出自动切回原麦）";
                TxtNoticeDesc.Text = string.Empty;
                TxtNoticeDesc.Visibility = Visibility.Collapsed;
                BtnNoticeAction.Content = "切回原麦";
                BannerNoticeWrap.Visibility = Visibility.Visible;
                return;
            }

            if (_isRunning && !defCaptureCable && !defRenderCable && outIsVirtualCable)
            {
                _weSwitchedDefaultMic = false;
                var actualMic = _micDevices.FirstOrDefault(d => d.IsDefault);
                string actualName = actualMic != null ? actualMic.Name : "物理麦克风";
                ApplyBannerTheme(false);
                _noticeAction = NoticeActionKind.SwitchMicToCable;
                TxtNoticeTitle.Text = "⚠ Windows 系统默认输入当前不是 CABLE Output";
                TxtNoticeDesc.Text = string.Format("当前系统默认输入为「{0}」，对方将听不到音乐；点击右侧一键切为虚拟输入", actualName);
                TxtNoticeDesc.Visibility = Visibility.Visible;
                BtnNoticeAction.Content = "切为 CABLE";
                BannerNoticeWrap.Visibility = Visibility.Visible;
                return;
            }

            if (defRenderCable || (!_isRunning && defCaptureCable))
            {
                ApplyBannerTheme(false);
                _noticeAction = NoticeActionKind.RestoreDefaults;
                TxtNoticeTitle.Text = "检测到默认设备停留在虚拟声卡上";
                TxtNoticeDesc.Text = "点击右侧一键恢复为物理耳机/麦克风。";
                TxtNoticeDesc.Visibility = Visibility.Visible;
                BtnNoticeAction.Content = "一键恢复";
                BannerNoticeWrap.Visibility = Visibility.Visible;
                return;
            }

            _noticeAction = NoticeActionKind.None;
            BannerNoticeWrap.Visibility = Visibility.Collapsed;
        }

        private void ApplyBannerTheme(bool teal)
        {
            if (teal)
            {
                if (BannerNoticeOuter != null) BannerNoticeOuter.Background = FreezeBrush(Color.FromRgb(134, 239, 172));
                BannerNotice.Background = FreezeBrush(Color.FromRgb(234, 251, 240));
                BannerNotice.Padding = new Thickness(10, 3, 10, 3);
                TxtNoticeTitle.FontSize = 11;
                TxtNoticeTitle.Foreground = FreezeBrush(Color.FromRgb(22, 101, 52));
                TxtNoticeDesc.Foreground = FreezeBrush(Color.FromRgb(21, 128, 61));
                TxtNoticeDesc.Visibility = Visibility.Collapsed;
            }
            else
            {
                if (BannerNoticeOuter != null) BannerNoticeOuter.Background = FreezeBrush(Color.FromRgb(245, 158, 11));
                BannerNotice.Background = FreezeBrush(Color.FromRgb(254, 243, 199));
                BannerNotice.Padding = new Thickness(11, 5, 11, 5);
                TxtNoticeTitle.FontSize = 11.5;
                TxtNoticeTitle.Foreground = FreezeBrush(Color.FromRgb(146, 64, 14));
                TxtNoticeDesc.Foreground = FreezeBrush(Color.FromRgb(120, 53, 15));
                TxtNoticeDesc.Visibility = Visibility.Visible;
            }
        }

        private void RefreshProcesses()
        {
            bool prev = _isInitializing;
            _isInitializing = true;
            var prevProc = CmbProcessSource.SelectedItem as ProcessItem;
            uint prevPid = prevProc != null ? prevProc.Pid : 0;
            string prevExe = prevProc != null ? prevProc.ProcessName : string.Empty;

            _processes = AudioEngineNative.EnumProcesses();
            CmbProcessSource.ItemsSource = _processes;

            var pick = (prevPid != 0 ? _processes.FirstOrDefault(p => p.Pid == prevPid) : null)
                       ?? (!string.IsNullOrEmpty(prevExe) ? _processes.FirstOrDefault(p => string.Equals(p.ProcessName, prevExe, StringComparison.OrdinalIgnoreCase)) : null)
                       ?? (!string.IsNullOrEmpty(_settings.LastProcessName) ? _processes.FirstOrDefault(p => string.Equals(p.ProcessName, _settings.LastProcessName, StringComparison.OrdinalIgnoreCase)) : null)
                       ?? _processes.FirstOrDefault(p => p.IsPlayingAudio && p.IsKnownMusic)
                       ?? _processes.FirstOrDefault(p => p.IsPlayingAudio)
                       ?? _processes.FirstOrDefault();
            CmbProcessSource.SelectedItem = pick;
            _isInitializing = prev;
            UpdateExternalLoopbackSummaryText();

            if (_isRunning && ChkExternalLoopback.IsChecked == true)
            {
                var mode = GetSelectedSourceMode();
                uint newPid = pick != null ? pick.Pid : 0;
                if (newPid != 0 && (newPid != _activeEngineTargetPid || mode != _activeEngineSourceMode))
                    HotSwapMusicSourceIfRunning();
            }
        }

        private void UpdateSignalFlowDisplay()
        {
            var mic = CmbMicDevice.SelectedItem as DeviceItem;
            var outDev = CmbOutputDevice.SelectedItem as DeviceItem;
            FlowMicText.Text = mic != null ? mic.ShortName : "未选择";
            FlowOutText.Text = outDev != null ? outDev.ShortName : "未选择";

            if (_lastActiveSlot >= 0 && _lastActiveSlot < _settings.SongSlots.Count)
            {
                FlowMusicHeader.Text = string.Format("槽位 {0:00}", _lastActiveSlot + 1);
                FlowMusicText.Text = _settings.SongSlots[_lastActiveSlot].DisplayName;
            }
            else if (_autoPhase == AutoBroadcastPhase.AiringTimeSignal || _autoPhase == AutoBroadcastPhase.PreparingTimeSignal)
            {
                FlowMusicHeader.Text = "整点报时中";
                FlowMusicText.Text = string.Format("{0:00}点整 · 压低原歌", _autoTargetHour);
            }
            else if (_autoPhase == AutoBroadcastPhase.BreathingGap)
            {
                FlowMusicHeader.Text = "报完留白";
                FlowMusicText.Text = "即将淡入节目单";
            }
            else if (!string.IsNullOrEmpty(_activeQueueTrackName) && _lastDeckNativeSlot == SpecialSlotQueueFile)
            {
                FlowMusicHeader.Text = "队列连播";
                FlowMusicText.Text = _activeQueueTrackName;
            }
            else if (!string.IsNullOrEmpty(_autoActiveFolderTrackName))
            {
                FlowMusicHeader.Text = "节目单连播";
                FlowMusicText.Text = _autoActiveFolderTrackName;
            }
            else if (ChkExternalLoopback.IsChecked == true)
            {
                var proc = CmbProcessSource.SelectedItem as ProcessItem;
                FlowMusicHeader.Text = _isExtLoopbackPflOnly ? "外部内录 · 仅自听" : "外部内录";
                FlowMusicText.Text = proc != null ? proc.FriendlyName : (_isExtLoopbackPflOnly ? "未上播" : "已启用");
            }
            else
            {
                FlowMusicHeader.Text = "快捷歌单";
                FlowMusicText.Text = "待播";
            }

            var mode = GetSelectedMixMode();
            bool micGainOn = (SldMicGain == null || SldMicGain.Value > 0.001);
            bool musicGainOn = (SldMusicGain == null || SldMusicGain.Value > 0.001);
            bool masterGainOn = (SldMasterGain == null || SldMasterGain.Value > 0.001);

            bool micRouteOn = _isRunning && !_isMasterMuted && mode != MixMode.MusicOnly && micGainOn;
            bool musicRouteActive = _isRunning && !_isMasterMuted && mode != MixMode.MicOnly && musicGainOn;
            bool hasSpecialAutoPlaying = _autoPhase == AutoBroadcastPhase.AiringTimeSignal || !string.IsNullOrEmpty(_autoActiveFolderTrackName);
            bool extOnAir = (ChkExternalLoopback.IsChecked == true) && !_isExtLoopbackPflOnly;
            bool hasPlayingMusic = musicRouteActive && ((_lastActiveSlot >= 0 && !_lastDeckPaused && !_lastDeckDuckAutoPaused) || hasSpecialAutoPlaying || extOnAir);
            bool hasPausedMusic = musicRouteActive && ((_lastActiveSlot >= 0 && (_lastDeckPaused || _lastDeckDuckAutoPaused)) || ((ChkExternalLoopback.IsChecked == true) && _isExtLoopbackPflOnly));
            bool anySourceEnabled = micRouteOn || musicRouteActive;
            bool outActive = _isRunning && !_isMasterMuted && masterGainOn && anySourceEnabled;

            // Keep uniform dark-slate metallic blocks with crisp independent LED indicators
            NodeMic.Opacity = (!micRouteOn) ? 0.78 : 1.0;
            NodeMusic.Opacity = (!musicRouteActive) ? 0.78 : 1.0;
            if (NodeMicOut != null) NodeMicOut.Opacity = (!outActive) ? 0.80 : 1.0;

            if (FlowMicLed != null)
            {
                if (_isMasterMuted || _isCoughMuted) FlowMicLed.Fill = BrushFlowLedRed;
                else if (micRouteOn) FlowMicLed.Fill = BrushFlowLedGreen;
                else FlowMicLed.Fill = BrushFlowLedOff;
            }
            if (FlowMusicLed != null)
            {
                if (_isMasterMuted || !musicRouteActive) FlowMusicLed.Fill = BrushFlowLedOff;
                else if (_autoPhase == AutoBroadcastPhase.AiringTimeSignal || _autoPhase == AutoBroadcastPhase.BreathingGap) FlowMusicLed.Fill = BrushFlowLedAmber;
                else if (hasPlayingMusic) FlowMusicLed.Fill = BrushFlowLedGreen;
                else if (hasPausedMusic) FlowMusicLed.Fill = BrushFlowLedAmber;
                else FlowMusicLed.Fill = BrushFlowLedOff;
            }
            if (FlowOutLed != null)
            {
                if (_isMasterMuted) FlowOutLed.Fill = BrushFlowLedRed;
                else if (outActive) FlowOutLed.Fill = BrushFlowLedGreen;
                else FlowOutLed.Fill = BrushFlowLedOff;
            }
            if (FlowArrow1 != null) FlowArrow1.Stroke = (micRouteOn && !_isCoughMuted) ? BrushFlowArrowOn : BrushFlowArrowOff;
            if (FlowArrow2 != null) FlowArrow2.Stroke = (outActive && (hasPlayingMusic || (micRouteOn && !_isCoughMuted))) ? BrushFlowArrowOn : BrushFlowArrowOff;
            if (IconEmergencyMute != null) IconEmergencyMute.Stroke = _isMasterMuted ? Brushes.White : BrushMuteIconIdle;
            UpdateAudioRoutingSummary();
        }

        private void UpdateAudioRoutingSummary()
        {
            // Duplicate signal path readout removed; top 3-module signal flow tray already shows live routing.
        }

        private void BtnToggleAudioRouting_Click(object sender, RoutedEventArgs e)
        {
            if (_isAudioRoutingInline) return;
            if (PopupAudioRouting == null || BtnToggleAudioRouting == null) return;
            bool wantOpen = BtnToggleAudioRouting.IsChecked == true;
            if (wantOpen && PopupPlayHistory != null && PopupPlayHistory.IsOpen)
            {
                PopupPlayHistory.IsOpen = false;
            }
            if (wantOpen && PlayQueuePopup != null && PlayQueuePopup.IsOpen)
            {
                PlayQueuePopup.IsOpen = false;
            }
            if (wantOpen)
            {
                SyncAudioRoutingPopupBounds();
                _restoreRoutingTriggerOnMouseUp = false;
                SetRoutingTriggerHitTest(false);
            }
            PopupAudioRouting.IsOpen = wantOpen;
            if (TxtRoutingBtnLabel != null) TxtRoutingBtnLabel.Text = wantOpen ? "收起音频路由" : "音频路由设置";
            if (IconRoutingArrow != null)
            {
                IconRoutingArrow.Data = Geometry.Parse(wantOpen
                    ? "M 0.5,4.2 L 3.5,1.2 L 6.5,4.2"
                    : "M 0.5,1.2 L 3.5,4.2 L 6.5,1.2");
            }
        }

        private void PopupAudioRouting_Closed(object sender, EventArgs e)
        {
            _lastRoutingPopupClosedTick = Environment.TickCount;
            if (BtnToggleAudioRouting != null) BtnToggleAudioRouting.IsChecked = false;
            if (TxtRoutingBtnLabel != null) TxtRoutingBtnLabel.Text = "音频路由设置";
            if (IconRoutingArrow != null) IconRoutingArrow.Data = Geometry.Parse("M 0.5,1.2 L 3.5,4.2 L 6.5,1.2");
            ScheduleRestorePopupTrigger(() =>
            {
                if (PopupAudioRouting == null || !PopupAudioRouting.IsOpen)
                    SetRoutingTriggerHitTest(true);
            }, ref _restoreRoutingTriggerOnMouseUp);
        }

        private MixMode GetSelectedMixMode()
        {
            if (RbModeMicOnly.IsChecked == true) return MixMode.MicOnly;
            if (RbModeMusicOnly.IsChecked == true) return MixMode.MusicOnly;
            return MixMode.MicAndMusic;
        }

        private void SetMixModeRadio(MixMode mode)
        {
            if (mode == MixMode.MicOnly) RbModeMicOnly.IsChecked = true;
            else if (mode == MixMode.MusicOnly) RbModeMusicOnly.IsChecked = true;
            else RbModeMicMusic.IsChecked = true;
        }

        private void SetMixMode(MixMode mode)
        {
            if (_isMasterMuted)
            {
                SetMasterMute(false, targetMode: mode);
                return;
            }
            if (GetSelectedMixMode() == mode) return;
            SetMixModeRadio(mode);
            if (_isInitializing)
            {
                PushMixParamsToEngine();
                UpdateSignalFlowDisplay();
                SaveSettings();
            }
        }

        private void ToggleMasterMute()
        {
            SetMasterMute(!_isMasterMuted);
        }

        private void SetMasterMute(bool mute, MixMode? targetMode = null)
        {
            _isSettingMuteMode = true;
            try
            {
                if (mute)
                {
                    if (!_isMasterMuted) _preMuteMixMode = GetSelectedMixMode();
                    _isMasterMuted = true;
                    AudioEngineNative.MMM_SetMasterMute(1);

                    // Pause active song, stop any special time-signal/folder deck, stop PFL and SFX without stopping the engine!
                    bool hadSpecialPlaying = (_lastDeckNativeSlot == SpecialSlotTimeSignal || _lastDeckNativeSlot == SpecialSlotFolderTrack || _lastDeckNativeSlot == SpecialSlotQueueFile || _wasSpecialSlotPlaying);
                    ClearPendingTransition();
                    CancelAutoBroadcastFlow(keepPlayingQueue: false);
                    if ((_lastActiveSlot >= 0 || _lastDeckNativeSlot == SpecialSlotQueueFile) && !_lastDeckPaused) PauseActiveSlot();
                    else if (hadSpecialPlaying && _lastDeckNativeSlot != SpecialSlotQueueFile)
                    {
                        AudioEngineNative.MMM_DeckStop();
                        ResetTransportUiToIdle();
                    }
                    if (_pflActiveSlot >= 0) StopPflPlayback();
                    AudioEngineNative.MMM_SfxStopAll();
                    SyncSfxActiveButtonVisual();

                    RbModeMicOnly.IsChecked = false;
                    RbModeMicMusic.IsChecked = false;
                    RbModeMusicOnly.IsChecked = false;
                    if (BtnEmergencyMute != null) BtnEmergencyMute.IsChecked = true;
                    SyncExternalAppVolumeToMonitor(0.0f);
                    TxtFooterStatus.Text = "紧急静音已激活：所有输出与监听 10ms 平滑归零，系统默认麦继续死锁在 CABLE Output";
                }
                else
                {
                    _isMasterMuted = false;
                    AudioEngineNative.MMM_SetMasterMute(0);
                    MixMode restore = targetMode ?? _preMuteMixMode;
                    SetMixModeRadio(restore);
                    if (BtnEmergencyMute != null) BtnEmergencyMute.IsChecked = false;
                    PushMixParamsToEngine();
                    SyncExternalAppVolumeToMonitor(_lastDuckGain);
                    TxtFooterStatus.Text = "已解除紧急静音，恢复正常混音输出";
                }
            }
            finally
            {
                _isSettingMuteMode = false;
            }
            UpdateOnAirPillUi();
            UpdateSignalFlowDisplay();
            SaveSettings();
        }

        private void BtnEmergencyMute_Click(object sender, RoutedEventArgs e)
        {
            bool wantMute = BtnEmergencyMute != null && BtnEmergencyMute.IsChecked == true;
            if (!_isRunning && wantMute)
            {
                if (BtnEmergencyMute != null) BtnEmergencyMute.IsChecked = false;
                TxtFooterStatus.Text = "调音台已停止，启动调音台后方可使用紧急静音";
                return;
            }
            SetMasterMute(wantMute);
        }

        private MusicSourceMode GetSelectedSourceMode()
        {
            if (ChkExternalLoopback.IsChecked != true) return MusicSourceMode.None;
            if (RbSrcInclude.IsChecked == true) return MusicSourceMode.ProcessInclude;
            if (RbSrcExclude.IsChecked == true) return MusicSourceMode.ProcessExclude;
            return MusicSourceMode.DeviceLoopback;
        }

        private void SetSourceModeRadio(MusicSourceMode mode)
        {
            if (mode == MusicSourceMode.ProcessExclude && RbSrcExclude.IsEnabled) RbSrcExclude.IsChecked = true;
            else if (mode == MusicSourceMode.DeviceLoopback) RbSrcDevice.IsChecked = true;
            else RbSrcInclude.IsChecked = true;
        }

        private void UpdateMixParamLabels()
        {
            TxtMicGain.Text = string.Format("{0:0}%", SldMicGain.Value * 100);
            TxtMusicGain.Text = string.Format("{0:0}%", SldMusicGain.Value * 100);
            if (TxtMasterGain != null && SldMasterGain != null) TxtMasterGain.Text = string.Format("{0:0}%", SldMasterGain.Value * 100);
            TxtMonitorGain.Text = string.Format("{0:0}%", SldMonitorGain.Value * 100);
            TxtDuckAmount.Text = string.Format("{0:0}%", SldDuckAmount.Value * 100);
            TxtDuckHold.Text = string.Format("{0:0.0}秒", SldDuckHold.Value);
            TxtDuckRelease.Text = string.Format("{0:0.0}秒", SldDuckRelease.Value);
        }

        private void MasterGain_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (TxtMasterGain != null) TxtMasterGain.Text = string.Format("{0:0}%", e.NewValue * 100.0);
            if (_isInitializing) return;
            AudioEngineNative.MMM_SetMasterGain((float)e.NewValue);
            UpdateSignalFlowDisplay();
            SaveSettings();
        }

        private void PushMixParamsToEngine()
        {
            double musicSlider = Math.Max(0.0, Math.Min(1.0, SldMusicGain.Value));
            float effectiveMusicGain = (float)(musicSlider * musicSlider);
            AudioEngineNative.MMM_SetMixParams(
                (int)GetSelectedMixMode(),
                (float)SldMicGain.Value,
                effectiveMusicGain,
                ChkDucking.IsChecked == true ? 1 : 0,
                (float)SldDuckAmount.Value,
                0.018f);
            AudioEngineNative.MMM_SetDuckingTiming(
                (int)Math.Round(SldDuckHold.Value * 1000.0),
                (int)Math.Round(SldDuckRelease.Value * 1000.0));
        }

        private float ComputeTargetExternalSessionVol(float duckGain)
        {
            if (_isMasterMuted)
            {
                return 0.0f;
            }
            double musicSlider = Math.Max(0.0, Math.Min(1.0, SldMusicGain.Value));
            double effMusic = musicSlider * musicSlider;
            double mon = Math.Max(0.0, Math.Min(1.0, SldMonitorGain.Value));

            if (_isExtLoopbackPflOnly)
            {
                if (mon <= 0.001 || _pflActiveSlot >= 0) return 0.0f;
                double audMusic = (GetSelectedMixMode() != MixMode.MicOnly && musicSlider > 0.001) ? effMusic : 1.0;
                double followPfl = (ChkMonitorFollowDuck.IsChecked == true && ChkDucking.IsChecked == true && GetSelectedMixMode() == MixMode.MicAndMusic)
                    ? Math.Max(0.0, Math.Min(1.0, duckGain))
                    : 1.0;
                return (float)Math.Max(0.0004, Math.Min(1.0, (mon * mon) * audMusic * followPfl));
            }

            if (GetSelectedMixMode() == MixMode.MicOnly || musicSlider <= 0.001)
            {
                return 0.0f;
            }
            if (mon <= 0.001)
            {
                return 0.0004f;
            }
            if (_pflActiveSlot >= 0)
            {
                return 0.0004f; // PFL Solo-in-Place: mute external loopback app in local headphones while keeping audience volume intact
            }

            double follow = (ChkMonitorFollowDuck.IsChecked == true && ChkDucking.IsChecked == true && GetSelectedMixMode() == MixMode.MicAndMusic)
                ? Math.Max(0.0, Math.Min(1.0, duckGain))
                : 1.0;
            double desiredHeadphoneVol = (mon * mon) * effMusic * follow;
            return (float)Math.Max(0.0004, Math.Min(1.0, desiredHeadphoneVol));
        }

        private void SyncExternalAppVolumeToMonitor(float duckGain = -1.0f)
        {
            if (duckGain >= 0.0f) _lastDuckGain = duckGain;

            bool shouldSync = _isRunning &&
                              ChkExternalLoopback.IsChecked == true &&
                              GetSelectedSourceMode() == MusicSourceMode.ProcessInclude &&
                              ChkSyncExternalVol.IsChecked == true &&
                              _activeEngineTargetPid != 0;

            if (!shouldSync)
            {
                _lastSyncedExtVol = -1.0f;
                AudioEngineNative.MMM_RestoreProcessTreeVolumes();
                AudioEngineNative.MMM_SetExternalCompGain(1.0f);
                return;
            }

            float sessionVol = ComputeTargetExternalSessionVol(_lastDuckGain);
            if (sessionVol <= 0.00001f)
            {
                AudioEngineNative.MMM_SetProcessTreeVolume(_activeEngineTargetPid, 0.0f);
                AudioEngineNative.MMM_SetExternalCompGain(1.0f);
                _lastSyncedExtVol = 0.0f;
                return;
            }

            int matched = AudioEngineNative.MMM_SetProcessTreeVolume(_activeEngineTargetPid, sessionVol);
            if (matched > 0)
            {
                AudioEngineNative.MMM_SetExternalCompGain(1.0f / sessionVol);
            }
            else
            {
                AudioEngineNative.MMM_SetExternalCompGain(1.0f);
            }
            _lastSyncedExtVol = sessionVol;
        }

        private void PushDspOptionsToEngine()
        {
            AudioEngineNative.MMM_SetDspOptions(
                ChkNoiseGate.IsChecked == true ? 1 : 0,
                0); // Loudness auto-boost removed in favor of 20-band EQ
            AudioEngineNative.MMM_SetNoiseGateStrength((float)SldNoiseGateStrength.Value);
        }

        private void UpdateNoiseGateUi()
        {
            if (TxtNoiseGateStrength == null || TxtNoiseGateHint == null || SldNoiseGateStrength == null || ChkNoiseGate == null) return;
            int pct = (int)Math.Round(SldNoiseGateStrength.Value * 100.0);
            TxtNoiseGateStrength.Text = pct + "%";
            bool on = ChkNoiseGate.IsChecked == true;
            SldNoiseGateStrength.IsEnabled = on;
            SldNoiseGateStrength.Opacity = on ? 1.0 : 0.45;
            if (!on)
            {
                TxtNoiseGateHint.Text = "已关闭 · 开启后可模拟动圈近讲隔离底噪";
            }
            else if (pct <= 30)
            {
                TxtNoiseGateHint.Text = "轻度防底噪（保留更多环境细节）";
            }
            else if (pct <= 65)
            {
                TxtNoiseGateHint.Text = "标准动圈防底噪（默认 55% · 90Hz低切）";
            }
            else if (pct <= 85)
            {
                TxtNoiseGateHint.Text = "强效动圈近讲（隔绝键盘/风扇杂音）";
            }
            else
            {
                TxtNoiseGateHint.Text = "极限动圈隔音（需贴近麦说话）";
            }
        }

        private void NoiseGateStrength_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_isInitializing || _settings == null) return;
            _settings.NoiseGateStrength = SldNoiseGateStrength.Value;
            UpdateNoiseGateUi();
            PushDspOptionsToEngine();
            SaveSettings();
        }

        private int GetSelectedMicFxPreset()
        {
            if (RbMicFx1 != null && RbMicFx1.IsChecked == true) return 1;
            if (RbMicFx2 != null && RbMicFx2.IsChecked == true) return 2;
            if (RbMicFx3 != null && RbMicFx3.IsChecked == true) return 3;
            if (RbMicFx4 != null && RbMicFx4.IsChecked == true) return 4;
            if (RbMicFx5 != null && RbMicFx5.IsChecked == true) return 5;
            return 0;
        }

        private void SetMicFxRadio(int preset)
        {
            switch (preset)
            {
                case 1: if (RbMicFx1 != null) RbMicFx1.IsChecked = true; break;
                case 2: if (RbMicFx2 != null) RbMicFx2.IsChecked = true; break;
                case 3: if (RbMicFx3 != null) RbMicFx3.IsChecked = true; break;
                case 4: if (RbMicFx4 != null) RbMicFx4.IsChecked = true; break;
                case 5: if (RbMicFx5 != null) RbMicFx5.IsChecked = true; break;
                default: if (RbMicFx0 != null) RbMicFx0.IsChecked = true; break;
            }
        }

        private static string GetMicFxDisplayName(int preset)
        {
            switch (preset)
            {
                case 1: return "唱歌混响";
                case 2: return "KTV回音";
                case 3: return "磁性电台";
                case 4: return "喊麦大厅";
                case 5: return "对讲机";
                default: return "原声";
            }
        }

        private void UpdateMicFxIntensityUi()
        {
            if (SldMicFxIntensity == null || TxtMicFxIntensity == null) return;
            bool hasFx = (GetSelectedMicFxPreset() != 0);
            SldMicFxIntensity.IsEnabled = hasFx;
            SldMicFxIntensity.Opacity = hasFx ? 1.0 : 0.45;
            TxtMicFxIntensity.Text = string.Format("{0:0}%", SldMicFxIntensity.Value * 100.0);
            TxtMicFxIntensity.Foreground = hasFx ? BrushKeyCapText : BrushTextMuted;
        }

        private void PushMicFxToEngine()
        {
            if (SldMicFxIntensity == null) return;
            AudioEngineNative.MMM_SetMicFx(GetSelectedMicFxPreset(), (float)SldMicFxIntensity.Value);
        }

        private void MicFx_Changed(object sender, RoutedEventArgs e)
        {
            if (_isInitializing) return;
            int preset = GetSelectedMicFxPreset();
            UpdateMicFxIntensityUi();
            PushMicFxToEngine();
            SaveSettings();
            if (sender is System.Windows.Controls.RadioButton)
            {
                TxtFooterStatus.Text = (preset == 0)
                    ? "麦克风音效已切换为：原声（纯净直通）"
                    : string.Format("麦克风音效已切换为：{0}（开启「耳返」可在耳机实时监听效果）", GetMicFxDisplayName(preset));
            }
        }

        private void PushEqParamsToEngine()
        {
            if (_settings == null) return;
            var bands = (_settings.EqBandsDb != null && _settings.EqBandsDb.Length == EqPresets.BandCount)
                ? _settings.EqBandsDb
                : new float[EqPresets.BandCount];
            AudioEngineNative.MMM_SetEqParams(
                _settings.EqEnabled ? 1 : 0,
                bands,
                _settings.EqPreampDb,
                _settings.EqStereoWidth);
        }

        private void EqToggle_Changed(object sender, RoutedEventArgs e)
        {
            if (_isInitializing) return;
            _settings.EqEnabled = ChkEqEnabled.IsChecked == true;
            PushEqParamsToEngine();
            if (_eqWindow != null && _eqWindow.IsVisible) _eqWindow.SyncFromSettings();
            SaveSettings();
            TxtFooterStatus.Text = _settings.EqEnabled
                ? string.Format("已开启 20 段均衡器（当前预设：{0}）", _settings.EqPresetName)
                : "已关闭 20 段均衡器（恢复音乐原声直通）";
        }

        private void BtnOpenEq_Click(object sender, RoutedEventArgs e)
        {
            if (_eqWindow == null)
            {
                _eqWindow = new EqWindow(_settings, () =>
                {
                    bool prev = _isInitializing;
                    _isInitializing = true;
                    ChkEqEnabled.IsChecked = _settings.EqEnabled;
                    _isInitializing = prev;
                    PushEqParamsToEngine();
                    SaveSettings();
                });
                _eqWindow.Owner = this;
            }
            else
            {
                _eqWindow.SyncFromSettings();
            }
            _eqWindow.Show();
            _eqWindow.Activate();
        }

        private void PushMonitorParamsToEngine()
        {
            AudioEngineNative.MMM_SetMonitorParams(
                (float)SldMonitorGain.Value,
                ChkMonitorMic.IsChecked == true ? 1 : 0);
            AudioEngineNative.MMM_SetMonitorFollowDuck(ChkMonitorFollowDuck.IsChecked == true ? 1 : 0);
        }

        private void SaveSettings()
        {
            if (_settings == null) return;
            var mic = CmbMicDevice.SelectedItem as DeviceItem;
            var outDev = CmbOutputDevice.SelectedItem as DeviceItem;
            var mon = CmbMonitorDevice.SelectedItem as DeviceItem;
            var lb = CmbLoopbackDevice.SelectedItem as DeviceItem;
            var proc = CmbProcessSource.SelectedItem as ProcessItem;

            _settings.MicDeviceId = mic != null ? mic.Id : string.Empty;
            _settings.OutputDeviceId = outDev != null ? outDev.Id : string.Empty;
            _settings.MonitorDeviceId = mon != null ? mon.Id : string.Empty;
            _settings.LoopbackDeviceId = lb != null ? lb.Id : string.Empty;
            if (proc != null) _settings.LastProcessName = proc.ProcessName;
            _settings.ExternalLoopbackEnabled = ChkExternalLoopback.IsChecked == true;
            _settings.MusicSourceMode = RbSrcExclude.IsChecked == true ? 1 : (RbSrcDevice.IsChecked == true ? 2 : 0);
            _settings.MixMode = (int)(_isMasterMuted ? _preMuteMixMode : GetSelectedMixMode());
            _settings.MicGain = SldMicGain.Value;
            _settings.MusicGain = SldMusicGain.Value;
            _settings.MasterGain = SldMasterGain != null ? SldMasterGain.Value : 1.0;
            _settings.MonitorGain = SldMonitorGain.Value;
            _settings.MonitorMicEnabled = ChkMonitorMic.IsChecked == true;
            _settings.MonitorFollowDuck = ChkMonitorFollowDuck.IsChecked == true;
            _settings.DuckingEnabled = ChkDucking.IsChecked == true;
            _settings.DuckingAmount = SldDuckAmount.Value;
            _settings.DuckingHoldSeconds = Math.Round(SldDuckHold.Value, 1);
            _settings.DuckingReleaseSeconds = Math.Round(SldDuckRelease.Value, 1);
            _settings.SyncExternalAppMonitorVolume = ChkSyncExternalVol.IsChecked == true;
            _settings.NoiseGateEnabled = ChkNoiseGate.IsChecked == true;
            _settings.NoiseGateStrength = SldNoiseGateStrength.Value;
            _settings.MicFxPreset = GetSelectedMicFxPreset();
            _settings.MicFxIntensity = SldMicFxIntensity.Value;
            _settings.MusicBoostEnabled = false;
            _settings.EqEnabled = ChkEqEnabled.IsChecked == true;
            _settings.HotkeysEnabled = ChkHotkeys.IsChecked == true;
            _settings.MinimizeToTray = ChkMinimizeToTray.IsChecked == true;
            _settings.AutoSwitchDefaultMic = ChkAutoSwitchMic.IsChecked == true;
            int curMode = GetSelectedDeckPlayMode();
            _settings.DeckPlayMode = (curMode == 3) ? _preQueueDeckPlayMode : curMode;
            _settings.DeckPlayModeMigrated = true;
            _settings.DeckLoopEnabled = (_settings.DeckPlayMode == 1);
            _settings.LoudnessNormEnabled = ChkLoudnessNorm.IsChecked == true;
            _settings.CrossfadeEnabled = ChkCrossfade.IsChecked == true;
            _settings.CrossfadeSeconds = SldCrossfadeSec.Value;
            _settings.LimiterEnabled = ChkLimiter.IsChecked == true;
            _settings.LimiterThresholdDb = SldLimiterThresh.Value;
            if (MiAutoRecordOnStart != null) _settings.AutoRecordOnStart = MiAutoRecordOnStart.IsChecked;
            if (!string.IsNullOrEmpty(_originalDefaultMicId))
            {
                _settings.SavedPhysicalMicId = _originalDefaultMicId;
                _settings.SavedPhysicalMicName = _originalDefaultMicName;
            }
            _settings.Save();
        }

        private bool StartMixingCore(bool silent)
        {
            var mic = CmbMicDevice.SelectedItem as DeviceItem;
            var outDev = CmbOutputDevice.SelectedItem as DeviceItem;
            var mon = CmbMonitorDevice.SelectedItem as DeviceItem;
            if (mic == null || outDev == null)
            {
                if (!silent) DarkDialog.Info(this, "提示", "请先选择物理麦克风和混音输出设备。", "知道了", isWarning: true);
                return false;
            }

            if (outDev.IsVirtualCable)
            {
                AudioEngineNative.MMM_EnsureDeviceMaxVolume(outDev.Id);
                var cOut = FindCableOutputDevice();
                if (cOut != null) AudioEngineNative.MMM_EnsureDeviceMaxVolume(cOut.Id);
            }

            PushMixParamsToEngine();
            AudioEngineNative.MMM_SetMasterGain((float)SldMasterGain.Value);
            AudioEngineNative.MMM_SetMasterMute(_isMasterMuted ? 1 : 0);
            PushDspOptionsToEngine();
            PushMicFxToEngine();
            PushEqParamsToEngine();
            PushMonitorParamsToEngine();

            var srcMode = GetSelectedSourceMode();
            var proc = CmbProcessSource.SelectedItem as ProcessItem;
            var lb = CmbLoopbackDevice.SelectedItem as DeviceItem;
            uint targetPid = (srcMode == MusicSourceMode.ProcessInclude || srcMode == MusicSourceMode.ProcessExclude) && proc != null ? proc.Pid : 0;

            var cfg = new NativeStartConfig
            {
                MicDeviceId = mic.Id,
                OutputDeviceId = outDev.Id,
                MusicSourceMode = (int)srcMode,
                TargetPid = targetPid,
                LoopbackDeviceId = lb != null ? lb.Id : string.Empty,
                MonitorDeviceId = mon != null ? mon.Id : string.Empty
            };

            string err;
            if (!AudioEngineNative.Start(cfg, out err))
            {
                if (!silent) DarkDialog.Info(this, "LiveDeck 错误", "启动调音台失败：\n" + err, "知道了", isWarning: true);
                return false;
            }

            NativeRuntimeStatus st;
            AudioEngineNative.MMM_GetStatus(out st);
            _activeEngineSourceMode = srcMode;
            _activeEngineTargetPid = targetPid;
            SetRunningUi(true, st.SampleRate);
            AudioEngineNative.MMM_SetLoopbackToAir(_isExtLoopbackPflOnly ? 0 : 1);
            AudioEngineNative.MMM_SetLimiterParams(ChkLimiter.IsChecked == true ? 1 : 0, (float)SldLimiterThresh.Value);
            TakeOverDefaultMicForCable();
            SyncExternalAppVolumeToMonitor();
            if (_settings.AutoRecordOnStart && !_isRecordingActive)
            {
                StartArchiveRecording(silentStart: true);
            }
            var curDefMic = _micDevices.FirstOrDefault(d => d.IsDefault);
            _lastObservedDefaultMicId = curDefMic != null ? curDefMic.Id : AudioEngineNative.GetDefaultDeviceId(true);
            UpdateNoticeBanner();
            SaveSettings();
            return true;
        }

        private void StopMixingCore()
        {
            ReleaseCoughMute(false);
            StopArchiveRecording(false);
            if (_isMasterMuted)
            {
                _isSettingMuteMode = true;
                try
                {
                    _isMasterMuted = false;
                    AudioEngineNative.MMM_SetMasterMute(0);
                    if (BtnEmergencyMute != null) BtnEmergencyMute.IsChecked = false;
                    SetMixModeRadio(_preMuteMixMode);
                }
                finally
                {
                    _isSettingMuteMode = false;
                }
            }
            AudioEngineNative.MMM_SfxStopAll();
            SyncSfxActiveButtonVisual();
            AudioEngineNative.MMM_RestoreProcessTreeVolumes();
            StopDeckPlayback();
            AudioEngineNative.MMM_Stop();
            _activeEngineSourceMode = MusicSourceMode.None;
            _activeEngineTargetPid = 0;
            SetRunningUi(false, 0);
            Keyboard.ClearFocus();
            bool restored = RestoreDefaultMicIfTakenOver();
            RefreshDevices();
            if (restored)
            {
                TxtFooterStatus.Text = "调音台已停止：已释放全部全局快捷键，系统默认麦克风已恢复";
                ShowToast("已恢复系统默认麦克风", string.Format("默认输入已切回「{0}」", GetDisplayOriginalMicName()), false);
            }
            else
            {
                TxtFooterStatus.Text = "调音台已停止：已释放全部全局快捷键";
            }
        }

        private int _lastEngineRate;

        private void UpdateEngineHealthNameplate()
        {
            string rateText = _lastEngineRate > 0
                ? string.Format("{0:0.#}kHz", _lastEngineRate / 1000.0)
                : "48kHz";

            if (_isMasterMuted)
            {
                if (EngineHealthSkirt != null) EngineHealthSkirt.Background = BrushHealthMuteBorder;
                if (EngineHealthCard != null) EngineHealthCard.Background = BrushHealthMuteBg;
                if (EngineHealthDot != null) EngineHealthDot.Fill = BrushHealthMuteDot;
                if (TxtEngineHealthTitle != null)
                {
                    TxtEngineHealthTitle.Text = "全局静音中";
                    TxtEngineHealthTitle.Foreground = BrushHealthMuteTitle;
                }
                if (EngineRatePill != null)
                {
                    EngineRatePill.Background = BrushRatePillMuteBg;
                    EngineRatePill.BorderBrush = BrushRatePillMuteBorder;
                }
                if (EngineRateDot != null) EngineRateDot.Fill = BrushRatePillMuteDot;
                if (TxtEngineRate != null)
                {
                    TxtEngineRate.Text = rateText + " · 全局静音";
                    TxtEngineRate.Foreground = BrushRatePillMuteText;
                }
                return;
            }
            if (_isRunning)
            {
                if (EngineHealthSkirt != null) EngineHealthSkirt.Background = BrushHealthRunBorder;
                if (EngineHealthCard != null) EngineHealthCard.Background = BrushHealthRunBg;
                if (EngineHealthDot != null) EngineHealthDot.Fill = BrushHealthRunDot;
                if (TxtEngineHealthTitle != null)
                {
                    TxtEngineHealthTitle.Text = "系统运行正常";
                    TxtEngineHealthTitle.Foreground = BrushHealthRunTitle;
                }
                if (EngineRatePill != null)
                {
                    EngineRatePill.Background = BrushRatePillRunBg;
                    EngineRatePill.BorderBrush = BrushRatePillRunBorder;
                }
                if (EngineRateDot != null) EngineRateDot.Fill = BrushRatePillRunDot;
                if (TxtEngineRate != null)
                {
                    TxtEngineRate.Text = rateText + " · 实时输出";
                    TxtEngineRate.Foreground = BrushRatePillRunText;
                }
            }
            else
            {
                if (EngineHealthSkirt != null) EngineHealthSkirt.Background = BrushHealthStopBorder;
                if (EngineHealthCard != null) EngineHealthCard.Background = BrushHealthStopBg;
                if (EngineHealthDot != null) EngineHealthDot.Fill = BrushHealthStopDot;
                if (TxtEngineHealthTitle != null)
                {
                    TxtEngineHealthTitle.Text = "调音台已停止";
                    TxtEngineHealthTitle.Foreground = BrushHealthStopTitle;
                }
                if (EngineRatePill != null)
                {
                    EngineRatePill.Background = BrushRatePillStopBg;
                    EngineRatePill.BorderBrush = BrushRatePillStopBorder;
                }
                if (EngineRateDot != null) EngineRateDot.Fill = BrushRatePillStopDot;
                if (TxtEngineRate != null)
                {
                    TxtEngineRate.Text = "48kHz · 已停止";
                    TxtEngineRate.Foreground = BrushRatePillStopText;
                }
            }
        }

        private void UpdateMasterPeakReadout(float outputLevel)
        {
            if (TxtMasterPeakDb == null) return;
            double level = Math.Max(0.0, Math.Min(2.0, outputLevel));
            if (level >= _smoothedOutPeak) _smoothedOutPeak = level;
            else _smoothedOutPeak = _smoothedOutPeak * 0.88 + level * 0.12;

            if (_smoothedOutPeak < 0.0008)
            {
                TxtMasterPeakDb.Text = "峰值 -∞ dB";
                TxtMasterPeakDb.Foreground = BrushPeakIdle;
                return;
            }
            double db = 20.0 * Math.Log10(_smoothedOutPeak);
            if (db > 0.0) db = 0.0;
            TxtMasterPeakDb.Text = string.Format("峰值 {0:0.0} dB", db);
            if (db >= -1.0) TxtMasterPeakDb.Foreground = BrushPeakClip;
            else if (db >= -6.0) TxtMasterPeakDb.Foreground = BrushPeakWarn;
            else TxtMasterPeakDb.Foreground = BrushPeakNormal;
        }

        private void RecordSongPlayHistory(int slotIndex)
        {
            if (_settings == null || slotIndex < 0 || slotIndex >= _settings.SongSlots.Count) return;
            var slot = _settings.SongSlots[slotIndex];
            if (slot == null || string.IsNullOrEmpty(slot.FilePath)) return;
            if (_lastHistorySlot == slotIndex && (DateTime.Now - _lastHistoryTime).TotalSeconds < 2.0) return;
            _lastHistorySlot = slotIndex;
            _lastHistoryTime = DateTime.Now;
            _settings.AddPlayHistory(slotIndex, slot);
            SaveSettings();
            if (PopupPlayHistory != null && PopupPlayHistory.IsOpen)
            {
                RebuildPlayHistoryPopupUi();
            }
        }

        private void BtnPlayHistory_Click(object sender, RoutedEventArgs e)
        {
            if (PopupPlayHistory == null || BtnPlayHistory == null) return;
            if (BtnPlayHistory.IsChecked == true)
            {
                CloseExtLoopbackGlassOverlay();
                if (PopupAudioRouting != null && PopupAudioRouting.IsOpen)
                {
                    PopupAudioRouting.IsOpen = false;
                }
                if (PlayQueuePopup != null && PlayQueuePopup.IsOpen)
                {
                    PlayQueuePopup.IsOpen = false;
                }
                RebuildPlayHistoryPopupUi();
                _restoreHistoryTriggerOnMouseUp = false;
                SetHistoryTriggerHitTest(false);
                PopupPlayHistory.IsOpen = true;
            }
            else
            {
                PopupPlayHistory.IsOpen = false;
            }
        }

        private void PopupPlayHistory_Closed(object sender, EventArgs e)
        {
            if (BtnPlayHistory != null) BtnPlayHistory.IsChecked = false;
            ScheduleRestorePopupTrigger(() =>
            {
                if (PopupPlayHistory == null || !PopupPlayHistory.IsOpen)
                    SetHistoryTriggerHitTest(true);
            }, ref _restoreHistoryTriggerOnMouseUp);
        }

        private void BtnClearPlayHistory_Click(object sender, RoutedEventArgs e)
        {
            if (_settings == null || _settings.PlayHistory == null) return;
            _settings.PlayHistory.Clear();
            SaveSettings();
            RebuildPlayHistoryPopupUi();
            TxtFooterStatus.Text = "已清空播放记录";
        }

        private void RebuildPlayHistoryPopupUi()
        {
            if (PanelPlayHistoryList == null || _settings == null) return;
            PanelPlayHistoryList.Children.Clear();
            var list = _settings.PlayHistory ?? new List<PlayHistoryItem>();
            if (TxtPlayHistoryCount != null) TxtPlayHistoryCount.Text = string.Format("{0} 条", list.Count);

            if (list.Count == 0)
            {
                PanelPlayHistoryList.Children.Add(new TextBlock
                {
                    Text = "暂无播放记录，点击任意歌曲起播后将自动记录在此",
                    FontSize = 11.5,
                    Foreground = BrushTextMuted,
                    HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                    Margin = new Thickness(0, 18, 0, 18)
                });
                return;
            }

            foreach (var entry in list)
            {
                var item = entry;
                var row = new Border
                {
                    Background = Brushes.White,
                    BorderBrush = FreezeBrush(Color.FromRgb(226, 232, 240)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(7),
                    Padding = new Thickness(8, 5, 8, 5),
                    Margin = new Thickness(0, 0, 0, 4)
                };
                var grid = new Grid();
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(56) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var txtTime = new TextBlock
                {
                    Text = string.IsNullOrEmpty(item.PlayedAt) ? "--:--:--" : item.PlayedAt,
                    Style = (Style)FindResource("MonoNumText"),
                    FontSize = 10.5,
                    Foreground = BrushTextMuted,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(txtTime, 0);
                grid.Children.Add(txtTime);

                var slotBadge = new Border
                {
                    Background = BrushSlotIdleBadgeBg,
                    BorderBrush = BrushSlotIdleBadgeBorder,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(4, 1, 4, 1),
                    Margin = new Thickness(0, 0, 6, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
                    Child = new TextBlock
                    {
                        Text = string.Format("{0:00}", item.SlotIndex + 1),
                        Style = (Style)FindResource("MonoNumText"),
                        FontSize = 10,
                        FontWeight = FontWeights.Bold,
                        Foreground = BrushSlotIdleBadgeText
                    }
                };
                Grid.SetColumn(slotBadge, 1);
                grid.Children.Add(slotBadge);

                var txtName = new TextBlock
                {
                    Text = item.DisplayName ?? "",
                    FontSize = 11.5,
                    FontWeight = FontWeights.Medium,
                    Foreground = FreezeBrush(Color.FromRgb(30, 41, 59)),
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 8, 0),
                    ToolTip = item.FilePath
                };
                Grid.SetColumn(txtName, 2);
                grid.Children.Add(txtName);

                var btnReplay = new System.Windows.Controls.Button
                {
                    Content = "重播",
                    Style = (Style)FindResource("TactileGrayButton"),
                    Padding = new Thickness(8, 2, 8, 2),
                    FontSize = 10.5,
                    VerticalAlignment = VerticalAlignment.Center
                };
                btnReplay.Click += (s, e) =>
                {
                    int targetIdx = -1;
                    for (int i = 0; i < _settings.SongSlots.Count; i++)
                    {
                        if (!string.IsNullOrEmpty(_settings.SongSlots[i].FilePath) &&
                            string.Equals(_settings.SongSlots[i].FilePath, item.FilePath, StringComparison.OrdinalIgnoreCase))
                        {
                            targetIdx = i;
                            break;
                        }
                    }
                    if (targetIdx >= 0)
                    {
                        PopupPlayHistory.IsOpen = false;
                        if (!File.Exists(item.FilePath))
                        {
                            TxtFooterStatus.Text = string.Format("找不到音频文件：「{0}」（可能已被移动或删除）", item.DisplayName);
                            return;
                        }
                        TriggerSlot(targetIdx, forceRestart: true);
                    }
                    else
                    {
                        TxtFooterStatus.Text = string.Format("该歌曲「{0}」已从当前歌槽移除，请重新载入后再播", item.DisplayName);
                    }
                };
                Grid.SetColumn(btnReplay, 3);
                grid.Children.Add(btnReplay);

                row.Child = grid;
                PanelPlayHistoryList.Children.Add(row);
            }
        }

        private void UpdateOnAirPillUi()
        {
            UpdateEngineHealthNameplate();
        }

        private void UpdateDuckLedIndicator(bool isDucking, float curDuckGain)
        {
            if (DuckLampBox == null) return;
            double intensity = 0.0;
            if (isDucking || curDuckGain < 0.985f)
            {
                intensity = Math.Max(0.0, Math.Min(1.0, (1.0 - curDuckGain) / 0.42));
                if (isDucking && intensity < 0.72) intensity = 0.72;
            }
            // Smooth incandescent-style visual ramp on the rectangular acrylic lamp box
            double cur = DuckLampBox.Intensity;
            double coeff = (intensity > cur) ? 0.58 : 0.22;
            double next = cur + (intensity - cur) * coeff;
            if (next < 0.022 && intensity == 0.0) next = 0.0;
            if (Math.Abs(next - cur) > 0.004 || (next == 0.0 && cur != 0.0))
            {
                DuckLampBox.Intensity = next;
            }

            string newLabel;
            if (next > 0.22)
            {
                int attenDb = (int)Math.Round(20.0 * Math.Log10(Math.Max(0.01, curDuckGain)));
                if (attenDb > -1) attenDb = -1;
                if (attenDb < -40) attenDb = -40;
                newLabel = string.Format("人声闪避\n{0} dB", attenDb);
            }
            else
            {
                newLabel = "人声闪避";
            }
            if (!string.Equals(DuckLampBox.LabelText, newLabel, StringComparison.Ordinal))
            {
                DuckLampBox.LabelText = newLabel;
            }
        }

        private void SetRunningUi(bool running, int rate)
        {
            _isRunning = running;
            _lastEngineRate = rate;
            RegisterHotkeysIfEnabled();
            if (running)
            {
                if (TxtToggleRunLabel != null) TxtToggleRunLabel.Text = "停止调音台";
                var stopBg = TryFindResource("MasterStopBtnBg") as System.Windows.Media.Brush;
                BtnToggleRun.Background = stopBg ?? BrushRunRedBg;
                BtnToggleRun.BorderBrush = FreezeBrush(Color.FromRgb(127, 29, 29));
                BtnToggleRun.Foreground = Brushes.White;
            }
            else
            {
                if (TxtToggleRunLabel != null) TxtToggleRunLabel.Text = "启动调音台";
                var startBg = TryFindResource("MasterStartBtnBg") as System.Windows.Media.Brush;
                BtnToggleRun.Background = startBg ?? BrushRunGreenBg;
                BtnToggleRun.BorderBrush = FreezeBrush(Color.FromRgb(20, 83, 45));
                BtnToggleRun.Foreground = Brushes.White;
                if (BarMic != null) BarMic.Reset();
                if (BarMusic != null) BarMusic.Reset();
                if (BarOutput != null) BarOutput.Reset();
                _clipMicHoldTicks = 0; _clipMusicHoldTicks = 0; _clipOutHoldTicks = 0;
                _smoothedOutPeak = 0.0;
                UpdateMasterPeakReadout(0.0f);
                if (ClipMic != null) ClipMic.Intensity = 0.0;
                if (ClipMusic != null) ClipMusic.Intensity = 0.0;
                if (ClipOutput != null) ClipOutput.Intensity = 0.0;
                UpdateDuckLedIndicator(false, 1.0f);
            }
            UpdateOnAirPillUi();
            UpdateTransportLampStates(false);
            UpdateSignalFlowDisplay();
        }

        private void HotSwapMusicSourceIfRunning()
        {
            if (!_isRunning) return;
            var mode = GetSelectedSourceMode();
            var proc = CmbProcessSource.SelectedItem as ProcessItem;
            var lb = CmbLoopbackDevice.SelectedItem as DeviceItem;
            uint pid = (mode == MusicSourceMode.ProcessInclude || mode == MusicSourceMode.ProcessExclude) && proc != null ? proc.Pid : 0;
            string lbId = lb != null ? lb.Id : string.Empty;

            string err;
            if (AudioEngineNative.UpdateMusicSource(mode, pid, lbId, out err))
            {
                _activeEngineSourceMode = mode;
                _activeEngineTargetPid = pid;
                SyncExternalAppVolumeToMonitor();
            }
        }

        private static int ComputeSecondsToNextHour(DateTime now)
        {
            if (now.Minute == 0 && now.Second == 0) return 0;
            return (59 - now.Minute) * 60 + (60 - now.Second);
        }

        private void UpdateBroadcastClock()
        {
            if (TxtBroadcastClock == null) return;
            DateTime now = DateTime.Now;
            if (now.Second == _lastClockSecond) return;
            _lastClockSecond = now.Second;
            TxtBroadcastClock.Text = now.ToString("HH:mm:ss");
            if (TxtBroadcastDate != null) TxtBroadcastDate.Text = now.ToString("yyyy-MM-dd");

            int secToNextHour = ComputeSecondsToNextHour(now);
            int adv = TimeSignalGenerator.FixedPipsAdvanceSeconds; // 固定提前 6 秒（XX:59:54 起播）
            bool autoLive = _settings != null && _settings.BroadcastAutoEnabled && _isRunning && !_isMasterMuted;
            bool canPreAlert = (_autoPhase == AutoBroadcastPhase.Idle || _autoPhase == AutoBroadcastPhase.PlayingProgramQueue);
            bool inPreAlert = autoLive && _settings.BroadcastPreAlertEnabled && canPreAlert &&
                              secToNextHour > 0 && secToNextHour <= 10 && secToNextHour > adv;

            if (TxtBroadcastWeekday != null)
            {
                if (_autoPhase == AutoBroadcastPhase.AiringTimeSignal || _autoPhase == AutoBroadcastPhase.PreparingTimeSignal)
                {
                    TxtBroadcastWeekday.Text = string.Format("● 正在报时 {0:00}点", _autoTargetHour);
                    TxtBroadcastWeekday.Foreground = BrushClockWeekdayAlert;
                }
                else if (inPreAlert)
                {
                    TxtBroadcastWeekday.Text = string.Format("报时倒数 {0:00}秒", secToNextHour);
                    TxtBroadcastWeekday.Foreground = BrushClockWeekdayAlert;
                }
                else
                {
                    string[] weekNames = { "星期日", "星期一", "星期二", "星期三", "星期四", "星期五", "星期六" };
                    int h = now.Hour;
                    string period = h < 6 ? "凌晨"
                        : h < 9 ? "早上"
                        : h < 12 ? "上午"
                        : h < 14 ? "中午"
                        : h < 18 ? "下午"
                        : "晚上";
                    TxtBroadcastWeekday.Text = weekNames[(int)now.DayOfWeek] + " · " + period;
                    TxtBroadcastWeekday.Foreground = BrushClockWeekdayIdle;
                }
            }

            if (BroadcastClockFrame != null)
            {
                BroadcastClockFrame.BorderBrush = (inPreAlert || _autoPhase == AutoBroadcastPhase.AiringTimeSignal)
                    ? BrushClockFrameAlert
                    : BrushClockFrameIdle;
            }

            // Trigger hourly time signal within [0, 1]s jitter tolerance (supports advance == 0 at XX:00:00)
            bool inTriggerWindow = (adv == 0)
                ? (now.Minute == 0 && now.Second <= 1)
                : (secToNextHour <= adv && secToNextHour >= Math.Max(0, adv - 1));
            if (autoLive && inTriggerWindow)
            {
                DateTime nextTop = (adv == 0 && now.Minute == 0)
                    ? new DateTime(now.Year, now.Month, now.Day, now.Hour, 0, 0)
                    : now.AddSeconds(secToNextHour);
                string hourKey = nextTop.ToString("yyyy-MM-dd-HH");
                if (!string.Equals(_autoLastTriggeredHourKey, hourKey, StringComparison.Ordinal))
                {
                    _autoLastTriggeredHourKey = hourKey;
                    StartHourlyTimeSignal(nextTop.Hour, isSimulation: false);
                }
            }
            if (_lastAutoStatusSecond != now.Second)
            {
                _lastAutoStatusSecond = now.Second;
                RefreshBroadcastAutoBarUi();
            }
        }

        private void UpdateBroadcastClockPulse()
        {
            if (BroadcastClockPreAlertGlow == null || _settings == null) return;
            DateTime now = DateTime.Now;
            int secToNextHour = ComputeSecondsToNextHour(now);
            int adv = TimeSignalGenerator.FixedPipsAdvanceSeconds;
            bool autoLive = _settings.BroadcastAutoEnabled && _isRunning && !_isMasterMuted;
            bool canPreAlert = (_autoPhase == AutoBroadcastPhase.Idle || _autoPhase == AutoBroadcastPhase.PlayingProgramQueue);
            if (_autoPhase == AutoBroadcastPhase.AiringTimeSignal || _autoPhase == AutoBroadcastPhase.PreparingTimeSignal)
            {
                BroadcastClockPreAlertGlow.Visibility = Visibility.Visible;
                BroadcastClockPreAlertGlow.Opacity = 0.55 + 0.25 * Math.Sin(_blinkTick * 0.20);
                if (BroadcastClockFrame != null) BroadcastClockFrame.Background = BrushClockFrameAlert;
                if (BroadcastAutoBarGlow != null)
                {
                    BroadcastAutoBarGlow.Visibility = Visibility.Visible;
                    BroadcastAutoBarGlow.Opacity = 0.45 + 0.22 * Math.Sin(_blinkTick * 0.20);
                }
            }
            else if (autoLive && _settings.BroadcastPreAlertEnabled && canPreAlert &&
                     secToNextHour > 0 && secToNextHour <= 10 && secToNextHour > adv)
            {
                BroadcastClockPreAlertGlow.Visibility = Visibility.Visible;
                BroadcastClockPreAlertGlow.Opacity = 0.16 + 0.34 * (0.5 + 0.5 * Math.Sin(_blinkTick * 0.28));
                if (BroadcastClockFrame != null) BroadcastClockFrame.Background = BrushClockFrameAlert;
                if (BroadcastAutoBarGlow != null)
                {
                    BroadcastAutoBarGlow.Visibility = Visibility.Visible;
                    BroadcastAutoBarGlow.Opacity = 0.12 + 0.20 * (0.5 + 0.5 * Math.Sin(_blinkTick * 0.28));
                }
            }
            else
            {
                if (BroadcastClockPreAlertGlow.Visibility != Visibility.Collapsed)
                {
                    BroadcastClockPreAlertGlow.Opacity = 0.0;
                    BroadcastClockPreAlertGlow.Visibility = Visibility.Collapsed;
                }
                if (BroadcastClockFrame != null) BroadcastClockFrame.Background = BrushClockFrameIdle;
                if (BroadcastAutoBarGlow != null && BroadcastAutoBarGlow.Visibility != Visibility.Collapsed)
                {
                    BroadcastAutoBarGlow.Opacity = 0.0;
                    BroadcastAutoBarGlow.Visibility = Visibility.Collapsed;
                }
            }
        }

        private void AutoStatusPill_Click(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            if (_settings == null) return;
            _settings.BroadcastAutoEnabled = !_settings.BroadcastAutoEnabled;
            SaveSettings();
            RefreshBroadcastAutoBarUi();
            TxtFooterStatus.Text = _settings.BroadcastAutoEnabled
                ? "已开启整点报时自动播控（提前 10 秒微光提醒，59分54秒起播 · 五低一高第 6 声准点落 00 秒）"
                : "已关闭整点报时自动播控";
        }

        private void BtnAutoOpenMenu_Click(object sender, RoutedEventArgs e)
        {
            int prevSource = _settings.BroadcastPlaylistSource;
            string prevFolder = _settings.BroadcastFolderPath ?? string.Empty;
            var dlg = new BroadcastScheduleWindow(
                _settings,
                auditionHour => AuditionSingleTimeSignal(auditionHour),
                () => SimulateHourlyFullFlow(),
                bumperPath => AuditionBumperFile(bumperPath))
            {
                Owner = this
            };
            dlg.ShowDialog();
            if (prevSource != _settings.BroadcastPlaylistSource ||
                !string.Equals(prevFolder, _settings.BroadcastFolderPath ?? string.Empty, StringComparison.OrdinalIgnoreCase))
            {
                _autoQueueCursor = -1;
            }
            RefreshBroadcastBankCache();
            RefreshBroadcastAutoBarUi();
        }

        private void BtnAutoNextTrack_Click(object sender, RoutedEventArgs e)
        {
            if (!_isRunning)
            {
                TxtFooterStatus.Text = "调音台已停止，请先点击左下角「启动调音台」再切歌";
                return;
            }
            if (_isMasterMuted)
            {
                TxtFooterStatus.Text = "当前处于「紧急静音」状态，请先取消紧急静音再切歌";
                return;
            }
            if (_autoPhase == AutoBroadcastPhase.AiringTimeSignal ||
                _autoPhase == AutoBroadcastPhase.PreparingTimeSignal ||
                _autoPhase == AutoBroadcastPhase.BreathingGap)
            {
                TxtFooterStatus.Text = "正在执行整点报时，如需中止请点右下角「停止」";
                return;
            }

            if (_cachedFolderTrackCount < 0) RefreshBroadcastBankCache();
            int trackCount = GetActiveProgramTrackCount();
            if (trackCount <= 0)
            {
                TxtFooterStatus.Text = "节目单当前为空，请先点击「节目单」勾选歌槽或选择本地文件夹";
                return;
            }

            // Manual skip wraps cleanly back to track #1 even when loop is off
            if (!_settings.BroadcastPlaylistLoop && !_settings.BroadcastPlaylistShuffle && _autoQueueCursor + 1 >= trackCount)
            {
                _autoQueueCursor = -1;
            }

            int fadeHalfMs = GetSequentialFadeHalfMs();
            if (fadeHalfMs > 0 && HasAudibleOutgoingDeck())
            {
                _autoFolderAdvancePending = false;
                BeginSequentialTransition(new PendingDeckTransition
                {
                    Kind = PendingTransitionKind.AutoNextProgramTrack,
                    FadeInMs = fadeHalfMs,
                    PreserveAutoQueue = true
                }, fadeHalfMs, "下一首节目单曲目");
            }
            else
            {
                StartNextProgramTrack(useFadeIn: false);
            }
        }

        private void BtnAutoTestNow_Click(object sender, RoutedEventArgs e)
        {
            SimulateHourlyFullFlow();
        }

        private void SimulateHourlyFullFlow()
        {
            if (!_isRunning)
            {
                TxtFooterStatus.Text = "调音台已停止，请先点击左下角「启动调音台」再试播整点报时";
                return;
            }
            if (_isMasterMuted)
            {
                TxtFooterStatus.Text = "当前处于「紧急静音」状态，请先取消紧急静音再试播整点报时";
                return;
            }
            int targetHour = (DateTime.Now.Hour + 1) % 24;
            StartHourlyTimeSignal(targetHour, isSimulation: true);
        }

        private void AuditionBumperFile(string bumperPath)
        {
            if (!_isRunning)
            {
                TxtFooterStatus.Text = "请先点击左下角「启动调音台」再试听片花音频";
                return;
            }
            if (_isMasterMuted)
            {
                TxtFooterStatus.Text = "当前处于「紧急静音」状态，请先取消紧急静音再试听片花";
                return;
            }
            if (string.IsNullOrWhiteSpace(bumperPath) || !File.Exists(bumperPath))
            {
                TxtFooterStatus.Text = "找不到指定的片花音频文件";
                return;
            }
            CancelAutoBroadcastFlow(keepPlayingQueue: false);
            ClearPendingTransition();
            float bumperGain = GetAuxTrackLoudnessGain(bumperPath);
            string err;
            if (!AudioEngineNative.DeckPlayFileTrim(SpecialSlotTimeSignal, bumperPath, 0, 0, false, bumperGain, 350, out err))
            {
                TxtFooterStatus.Text = "试听片花失败：" + err;
                return;
            }
            string name = Path.GetFileNameWithoutExtension(bumperPath);
            _lastSpecialFilePath = bumperPath;
            _autoCurrentClipStageLabel = "片花试听中";
            _autoCurrentClipNowPlaying = string.Format("片花试听 · {0}（说话时遵循全局人声闪避）", name);
            _lastActiveSlot = -1;
            _lastDeckNativeSlot = SpecialSlotTimeSignal;
            _wasSpecialSlotPlaying = true;
            _lastDeckPaused = false;
            UpdatePadHighlights(-1, false, 0, 0);
            UpdateStopHotkeyLabel();
            UpdateSignalFlowDisplay();
            TxtFooterStatus.Text = "正在试听片花 / 台呼：" + name;
        }

        private void AuditionSingleTimeSignal(int hour)
        {
            if (!_isRunning)
            {
                TxtFooterStatus.Text = "请先点击左下角「启动调音台」再试听报时音频";
                return;
            }
            if (_isMasterMuted)
            {
                TxtFooterStatus.Text = "当前处于「紧急静音」状态，请先取消紧急静音再试听报时";
                return;
            }
            CancelAutoBroadcastFlow(keepPlayingQueue: false);
            ClearPendingTransition();
            _auditionGen++;
            _autoPrepGen++;

            string pipsPath;
            try
            {
                pipsPath = TimeSignalGenerator.EnsureFixedSixPipsPath();
            }
            catch (Exception ex)
            {
                TxtFooterStatus.Text = "读取内置六声报时音频失败：" + ex.Message;
                return;
            }

            float pipsGain = GetAuxTrackLoudnessGain(pipsPath);
            string err;
            if (!AudioEngineNative.DeckPlayFileTrim(SpecialSlotTimeSignal, pipsPath, 0, 0, false, pipsGain, 350, out err))
            {
                TxtFooterStatus.Text = "试听报时失败：" + err;
                return;
            }

            _lastSpecialFilePath = pipsPath;
            _autoTargetHour = ((hour % 24) + 24) % 24;
            _autoPhase = AutoBroadcastPhase.Idle; // single audition, no playlist chain
            _autoCurrentClipStageLabel = string.Empty;
            _autoCurrentClipNowPlaying = string.Empty;
            _lastActiveSlot = -1;
            _lastDeckNativeSlot = SpecialSlotTimeSignal;
            _wasSpecialSlotPlaying = true;
            _lastDeckPaused = false;
            UpdatePadHighlights(-1, false, 0, 0);
            UpdateStopHotkeyLabel();
            UpdateSignalFlowDisplay();

            int targetHourLocal = _autoTargetHour;
            bool isCustomVoice;
            string voicePath = TimeSignalGenerator.ResolveHourVoicePath(targetHourLocal, out isCustomVoice);
            bool hasVoice = !string.IsNullOrEmpty(voicePath) && File.Exists(voicePath);
            TxtFooterStatus.Text = hasVoice
                ? string.Format("正在试听 {0:00}点整报时（固定六声嘀 + {1}）· 已对齐 -14 LUFS",
                    targetHourLocal, isCustomVoice ? "自定义替换语音" : "默认内置语音")
                : string.Format("正在试听 {0:00}点整报时（固定六声嘀）", targetHourLocal);

            if (hasVoice)
            {
                _autoPendingBroadcastSteps.Enqueue(new BroadcastClipStep
                {
                    FilePath = voicePath,
                    StageLabel = isCustomVoice ? "自录语音中" : "默认语音中",
                    NowPlayingText = string.Format("整点报时 · {0:00}点整（{1}播报中 / 说话自动闪避）",
                        targetHourLocal, isCustomVoice ? "自定义语音" : "默认内置语音")
                });
                _ = System.Threading.Tasks.Task.Run(() => GetAuxTrackLoudnessGain(voicePath, forceAnalyze: true));
            }
        }

        private void StartHourlyTimeSignal(int targetHour, bool isSimulation)
        {
            if (!_isRunning || _isMasterMuted) return;
            if (_pflActiveSlot >= 0) StopPflPlayback();
            if (GetSelectedMixMode() == MixMode.MicOnly) SetMixMode(MixMode.MicAndMusic);

            _auditionGen++;
            _autoPrepGen++;
            ClearPendingTransition();
            _autoPendingBroadcastSteps.Clear();
            _autoCurrentClipStageLabel = string.Empty;
            _autoCurrentClipNowPlaying = string.Empty;
            _autoTargetHour = ((targetHour % 24) + 24) % 24;
            _autoQueueCursor = -1;
            _autoActiveFolderPath = string.Empty;
            _autoActiveFolderTrackName = string.Empty;
            _autoFolderAdvancePending = false;

            // Start the fixed 6-pip radio MP3 IMMEDIATELY on the UI thread so pip #6 lands on exact XX:00:00!
            string pipsPath;
            try
            {
                pipsPath = TimeSignalGenerator.EnsureFixedSixPipsPath();
            }
            catch (Exception ex)
            {
                CancelAutoBroadcastFlow(keepPlayingQueue: false);
                TxtFooterStatus.Text = "读取内置六声报时音频失败：" + ex.Message;
                return;
            }

            float pipsGain = GetAuxTrackLoudnessGain(pipsPath);
            string err;
            // 350ms smooth fade-out of any currently playing song (MP3 has 0.95s lead-in silence, so zero overlap!)
            if (!AudioEngineNative.DeckPlayFileTrim(SpecialSlotTimeSignal, pipsPath, 0, 0, false, pipsGain, 350, out err))
            {
                CancelAutoBroadcastFlow(keepPlayingQueue: false);
                TxtFooterStatus.Text = "整点报时启动失败：" + err;
                return;
            }

            _lastSpecialFilePath = pipsPath;
            _autoPhase = AutoBroadcastPhase.AiringTimeSignal;
            _lastActiveSlot = -1;
            _lastDeckNativeSlot = SpecialSlotTimeSignal;
            _wasSpecialSlotPlaying = true;
            _lastDeckPaused = false;
            UpdatePadHighlights(-1, false, 0, 0);
            UpdateStopHotkeyLabel();
            UpdateSignalFlowDisplay();
            RefreshBroadcastAutoBarUi();

            int targetHourLocal = _autoTargetHour;
            bool isCustomVoice;
            string voicePath = TimeSignalGenerator.ResolveHourVoicePath(targetHourLocal, out isCustomVoice);
            bool hasVoice = !string.IsNullOrEmpty(voicePath) && File.Exists(voicePath);
            string bumperPath = _settings.BroadcastBumperPath ?? string.Empty;
            bool hasBumper = !string.IsNullOrWhiteSpace(bumperPath) && File.Exists(bumperPath);
            string bumperName = hasBumper ? Path.GetFileNameWithoutExtension(bumperPath) : string.Empty;

            TxtNowPlaying.Text = string.Format("整点报时 {0:00}点整（五低一高 · 第 6 声准点落 00 秒 / 说话自动闪避）", _autoTargetHour);
            TxtFooterStatus.Text = string.Format("{0}正在播报 {1:00}点整（固定六声嘀{2}{3} → 留白 {4:0.0}秒 → 淡入节目单）",
                isSimulation ? "【模拟试播】" : "",
                _autoTargetHour,
                hasVoice ? (isCustomVoice ? " → 自定义语音" : " → 默认语音") : "",
                hasBumper ? " → 片花" : "",
                _settings.BroadcastGapSeconds);

            if (hasVoice)
            {
                _autoPendingBroadcastSteps.Enqueue(new BroadcastClipStep
                {
                    FilePath = voicePath,
                    StageLabel = isCustomVoice ? "自录语音中" : "默认语音中",
                    NowPlayingText = string.Format("整点报时 · {0:00}点整（{1}播报中 / 说话自动闪避）",
                        targetHourLocal, isCustomVoice ? "自定义语音" : "默认内置语音")
                });
            }
            if (hasBumper)
            {
                _autoPendingBroadcastSteps.Enqueue(new BroadcastClipStep
                {
                    FilePath = bumperPath,
                    StageLabel = "片花播报中",
                    NowPlayingText = string.Format("电台片花 / 台呼 · {0}（说话自动闪避）", bumperName)
                });
            }
            if (hasVoice || hasBumper)
            {
                _ = System.Threading.Tasks.Task.Run(() =>
                {
                    if (hasVoice) GetAuxTrackLoudnessGain(voicePath, forceAnalyze: true);
                    if (hasBumper) GetAuxTrackLoudnessGain(bumperPath, forceAnalyze: true);
                });
            }
        }

        private void CancelAutoBroadcastFlow(bool keepPlayingQueue)
        {
            _autoPhase = keepPlayingQueue ? AutoBroadcastPhase.PlayingProgramQueue : AutoBroadcastPhase.Idle;
            _autoGapEndUtc = DateTime.MinValue;
            if (!keepPlayingQueue)
            {
                _auditionGen++;
                _autoPrepGen++;
                _autoPendingBroadcastSteps.Clear();
                _autoCurrentClipStageLabel = string.Empty;
                _autoCurrentClipNowPlaying = string.Empty;
                _autoQueueCursor = -1;
                _autoActiveFolderPath = string.Empty;
                _autoActiveFolderTrackName = string.Empty;
                _autoFolderDurMs = 0;
                _autoFolderTrackCount = 0;
                _autoFolderAdvancePending = false;
            }
            RefreshBroadcastAutoBarUi();
            UpdateSignalFlowDisplay();
        }

        private List<int> GetValidBroadcastSlotQueue()
        {
            var res = new List<int>();
            if (_settings == null || _settings.BroadcastSlotQueue == null) return res;
            for (int i = 0; i < _settings.BroadcastSlotQueue.Count; i++)
            {
                int idx = _settings.BroadcastSlotQueue[i];
                if (idx >= 0 && idx < _settings.SongSlots.Count &&
                    !string.IsNullOrEmpty(_settings.SongSlots[idx].FilePath) &&
                    File.Exists(_settings.SongSlots[idx].FilePath))
                {
                    res.Add(idx);
                }
            }
            return res;
        }

        private void RefreshBroadcastBankCache()
        {
            try
            {
                bool[] perHour;
                _cachedCustomVoiceCount = TimeSignalGenerator.CountReadyCustomFiles(out perHour);
            }
            catch
            {
                _cachedCustomVoiceCount = 0;
            }
            try
            {
                if (_settings != null && !string.IsNullOrWhiteSpace(_settings.BroadcastFolderPath))
                    _cachedFolderTrackCount = TimeSignalGenerator.ScanFolderTracks(_settings.BroadcastFolderPath).Count;
                else
                    _cachedFolderTrackCount = 0;
            }
            catch
            {
                _cachedFolderTrackCount = 0;
            }
        }

        private int GetActiveProgramTrackCount()
        {
            if (_settings == null) return 0;
            if (_settings.BroadcastPlaylistSource == 1)
            {
                if (_cachedFolderTrackCount < 0) RefreshBroadcastBankCache();
                return Math.Max(0, _cachedFolderTrackCount);
            }
            return GetValidBroadcastSlotQueue().Count;
        }

        private string GetNextTargetSummaryLabel()
        {
            if (_settings == null) return "未选节目单";
            if (_settings.BroadcastPlaylistSource == 1)
            {
                int fc = GetActiveProgramTrackCount();
                if (fc == 0) return "未选文件夹";
                return string.Format("文件夹({0}首)", fc);
            }
            var q = GetValidBroadcastSlotQueue();
            if (q.Count == 0) return "未选歌槽";
            int first = q[0];
            return string.Format("{0:00} {1}", first + 1, _settings.SongSlots[first].DisplayName);
        }

        private void StartNextProgramTrack(bool useFadeIn, int overrideFadeInMs = 0)
        {
            if (!_isRunning || _isMasterMuted)
            {
                CancelAutoBroadcastFlow(keepPlayingQueue: false);
                return;
            }
            int fadeInMs = (overrideFadeInMs >= 100)
                ? overrideFadeInMs
                : (useFadeIn ? Math.Max(200, (int)Math.Round(_settings.BroadcastFadeInSeconds * 1000.0)) : GetSequentialFadeHalfMs());

            if (_settings.BroadcastPlaylistSource == 1)
            {
                var tracks = TimeSignalGenerator.ScanFolderTracks(_settings.BroadcastFolderPath);
                if (tracks.Count == 0)
                {
                    CancelAutoBroadcastFlow(keepPlayingQueue: false);
                    if (_wasSpecialSlotPlaying) ResetTransportUiToIdle();
                    TxtFooterStatus.Text = "报时已结束（节目单文件夹为空，未自动起歌）";
                    return;
                }
                int nextPos;
                if (_settings.BroadcastPlaylistShuffle && tracks.Count > 1)
                {
                    nextPos = _autoRng.Next(tracks.Count);
                    if (nextPos == _autoQueueCursor) nextPos = (nextPos + 1) % tracks.Count;
                }
                else
                {
                    nextPos = _autoQueueCursor + 1;
                    if (nextPos >= tracks.Count)
                    {
                        if (_settings.BroadcastPlaylistLoop) nextPos = 0;
                        else
                        {
                            CancelAutoBroadcastFlow(keepPlayingQueue: false);
                            if (_wasSpecialSlotPlaying) ResetTransportUiToIdle();
                            TxtFooterStatus.Text = "节目单文件夹曲目已全部播完";
                            return;
                        }
                    }
                }
                _autoQueueCursor = nextPos;
                string trackPath = tracks[nextPos];
                string trackName = Path.GetFileNameWithoutExtension(trackPath);
                float folderGain = GetAuxTrackLoudnessGain(trackPath);
                string err;
                bool started = (fadeInMs >= 100)
                    ? AudioEngineNative.DeckPlayFileTrimFadeIn(SpecialSlotFolderTrack, trackPath, 0, 0, false, folderGain, fadeInMs, out err)
                    : AudioEngineNative.DeckPlayFileTrim(SpecialSlotFolderTrack, trackPath, 0, 0, false, folderGain, 0, out err);

                if (!started)
                {
                    TxtFooterStatus.Text = "节目单切歌失败：" + err;
                    CancelAutoBroadcastFlow(keepPlayingQueue: false);
                    if (_wasSpecialSlotPlaying) ResetTransportUiToIdle();
                    return;
                }
                _lastSpecialFilePath = trackPath;
                _autoPhase = AutoBroadcastPhase.PlayingProgramQueue;
                _autoActiveFolderPath = trackPath;
                _autoActiveFolderTrackName = trackName;
                _autoFolderDurMs = AudioEngineNative.MMM_ProbeAudioDurationMs(trackPath);
                _autoFolderTrackCount = tracks.Count;
                _cachedFolderTrackCount = tracks.Count;
                _autoFolderAdvancePending = true;
                _autoFolderInstanceId++;
                _lastActiveSlot = -1;
                _lastDeckNativeSlot = SpecialSlotFolderTrack;
                _wasSpecialSlotPlaying = true;
                _lastDeckPaused = false;
                _lastIsFadingOut = false;
                UpdatePadHighlights(-1, false, 0, 0);
                UpdateStopHotkeyLabel();
                UpdateSignalFlowDisplay();
                RefreshBroadcastAutoBarUi();
                TxtFooterStatus.Text = string.Format("节目单连播 ({0}/{1})：{2}", nextPos + 1, tracks.Count, trackName);
            }
            else
            {
                var q = GetValidBroadcastSlotQueue();
                if (q.Count == 0)
                {
                    CancelAutoBroadcastFlow(keepPlayingQueue: false);
                    if (_wasSpecialSlotPlaying) ResetTransportUiToIdle();
                    TxtFooterStatus.Text = "报时已结束（未勾选节目单歌槽，请点「节目单」勾选）";
                    return;
                }
                int nextPos;
                if (_settings.BroadcastPlaylistShuffle && q.Count > 1)
                {
                    nextPos = _autoRng.Next(q.Count);
                    if (nextPos == _autoQueueCursor) nextPos = (nextPos + 1) % q.Count;
                }
                else
                {
                    nextPos = _autoQueueCursor + 1;
                    if (nextPos >= q.Count)
                    {
                        if (_settings.BroadcastPlaylistLoop) nextPos = 0;
                        else
                        {
                            CancelAutoBroadcastFlow(keepPlayingQueue: false);
                            if (_wasSpecialSlotPlaying) ResetTransportUiToIdle();
                            TxtFooterStatus.Text = "节目单歌槽队列已全部播完";
                            return;
                        }
                    }
                }
                _autoQueueCursor = nextPos;
                int slotIdx = q[nextPos];
                var slot = _settings.SongSlots[slotIdx];
                float trackGain = GetEffectiveTrackGain(slot);
                int startMs = Math.Max(0, slot.StartPositionMs);
                string err;
                _autoSuppressManualCancel = true;
                try
                {
                    bool started = (fadeInMs >= 100)
                        ? AudioEngineNative.DeckPlayFileTrimFadeIn(slotIdx, slot.FilePath, startMs, slot.EndPositionMs, false, trackGain, fadeInMs, out err)
                        : AudioEngineNative.DeckPlayFileTrim(slotIdx, slot.FilePath, startMs, slot.EndPositionMs, false, trackGain, 0, out err);

                    if (!started)
                    {
                        TxtFooterStatus.Text = "节目单切歌失败：" + err;
                        CancelAutoBroadcastFlow(keepPlayingQueue: false);
                        if (_wasSpecialSlotPlaying) ResetTransportUiToIdle();
                        return;
                    }
                    _playInstanceId++;
                    _autoPhase = AutoBroadcastPhase.PlayingProgramQueue;
                    _autoActiveFolderPath = string.Empty;
                    _autoActiveFolderTrackName = string.Empty;
                    _lastActiveSlot = slotIdx;
                    _lastDeckNativeSlot = slotIdx;
                    _wasSpecialSlotPlaying = false;
                    _lastPlayedSlot = slotIdx;
                    _lastDeckPaused = false;
                    _lastIsFadingOut = false;
                    _lastDeckPosMs = startMs;
                    _lastDeckDurMs = slot.DurationMs;
                    UpdatePadHighlights(slotIdx, false, startMs, slot.DurationMs);
                    UpdateTransportNowPlayingImmediate(slotIdx, false, startMs, slot.DurationMs);
                    EnsureSlotVisibleCentered(slotIdx);
                    UpdateStopHotkeyLabel();
                    UpdateSignalFlowDisplay();
                    RefreshBroadcastAutoBarUi();
                    RecordSongPlayHistory(slotIdx);
                    TxtFooterStatus.Text = string.Format("节目单已{0}切入 [{1:00}] {2}",
                        fadeInMs >= 100 ? string.Format("{0:0.0}秒淡入", fadeInMs / 1000.0) : "平滑",
                        slotIdx + 1, slot.DisplayName);
                }
                finally
                {
                    _autoSuppressManualCancel = false;
                }
            }
        }

        private void UpdateBeepDots(int elapsedMs)
        {
            System.Windows.Shapes.Ellipse[] dots = { AutoBeepDot0, AutoBeepDot1, AutoBeepDot2, AutoBeepDot3, AutoBeepDot4, AutoBeepDot5 };
            int[] pipStarts = { 950, 1950, 2950, 3950, 4950, 5950 }; // Measured exact onsets of radio_time_signal_6pips.mp3
            if (elapsedMs >= 6650)
            {
                for (int i = 0; i < dots.Length; i++) if (dots[i] != null) dots[i].Fill = BrushBeepGreen;
                return;
            }
            int activeIdx = -1;
            for (int i = 0; i < pipStarts.Length; i++)
            {
                if (elapsedMs >= pipStarts[i]) activeIdx = i;
            }
            for (int i = 0; i < dots.Length; i++)
            {
                if (dots[i] == null) continue;
                if (i < activeIdx) dots[i].Fill = BrushBeepGreen;
                else if (i == activeIdx) dots[i].Fill = BrushBeepAmber;
                else dots[i].Fill = BrushBeepOff;
            }
        }

        private void RefreshBroadcastAutoBarUi()
        {
            if (BroadcastAutoBar == null || _settings == null) return;
            if (_cachedCustomVoiceCount < 0 || _cachedFolderTrackCount < 0)
            {
                RefreshBroadcastBankCache();
            }

            DateTime now = DateTime.Now;
            DateTime nextTop = new DateTime(now.Year, now.Month, now.Day, now.Hour, 0, 0).AddHours(1);
            int secToNext = ComputeSecondsToNextHour(now);
            int adv = TimeSignalGenerator.FixedPipsAdvanceSeconds;
            bool autoLive = _settings.BroadcastAutoEnabled && _isRunning && !_isMasterMuted;
            bool inPreAlert = autoLive && _settings.BroadcastPreAlertEnabled &&
                              (_autoPhase == AutoBroadcastPhase.Idle || _autoPhase == AutoBroadcastPhase.PlayingProgramQueue) &&
                              secToNext > 0 && secToNext <= 10 && secToNext > adv;

            if (TxtAutoNextTarget != null)
            {
                TxtAutoNextTarget.Text = "切 " + GetNextTargetSummaryLabel();
            }

            int trackCount = GetActiveProgramTrackCount();
            bool isBusyAiring = (_autoPhase == AutoBroadcastPhase.AiringTimeSignal ||
                                 _autoPhase == AutoBroadcastPhase.PreparingTimeSignal ||
                                 _autoPhase == AutoBroadcastPhase.BreathingGap);

            if (AutoStrategyPill != null)
            {
                AutoStrategyPill.Visibility = isBusyAiring ? Visibility.Collapsed : Visibility.Visible;
                if (!isBusyAiring && TxtAutoStrategy != null)
                {
                    string order = _settings.BroadcastPlaylistShuffle ? "随机" : "顺序";
                    string loopTxt = _settings.BroadcastPlaylistLoop ? "循环" : "单遍";
                    TxtAutoStrategy.Text = string.Format("{0}{1}·{2}首", order, loopTxt, trackCount);
                    AutoStrategyPill.ToolTip = string.Format("当前节目单：{0}{1} · {2}首 · 报后留白 {3:0.0}s（点击修改）",
                        order, loopTxt, trackCount, _settings.BroadcastGapSeconds);
                }
            }

            if (AutoVoiceBankPill != null)
            {
                AutoVoiceBankPill.Visibility = isBusyAiring ? Visibility.Collapsed : Visibility.Visible;
                if (!isBusyAiring && TxtAutoVoiceBank != null)
                {
                    int vc = Math.Max(0, Math.Min(24, _cachedCustomVoiceCount));
                    if (vc >= 24)
                    {
                        TxtAutoVoiceBank.Text = "自定 24/24 ✓";
                        AutoVoiceBankPill.Background = BrushVoiceBankFullBg;
                        AutoVoiceBankPill.BorderBrush = BrushVoiceBankFullBorder;
                        TxtAutoVoiceBank.Foreground = BrushVoiceBankFullFg;
                        AutoVoiceBankPill.ToolTip = "全部 24 个整点均已替换为自定义报时语音（点击进入「节目单」管理或恢复默认）";
                    }
                    else if (vc > 0)
                    {
                        TxtAutoVoiceBank.Text = string.Format("内置24·改{0}", vc);
                        AutoVoiceBankPill.Background = BrushVoiceBankPartBg;
                        AutoVoiceBankPill.BorderBrush = BrushVoiceBankPartBorder;
                        TxtAutoVoiceBank.Foreground = BrushVoiceBankPartFg;
                        AutoVoiceBankPill.ToolTip = string.Format("已内置全套 00~23 点默认报时语音，其中 {0} 个整点已替换为自定义音频（点击管理）", vc);
                    }
                    else
                    {
                        TxtAutoVoiceBank.Text = "内置 24/24 ✓";
                        AutoVoiceBankPill.Background = BrushVoiceBankFullBg;
                        AutoVoiceBankPill.BorderBrush = BrushVoiceBankFullBorder;
                        TxtAutoVoiceBank.Foreground = BrushVoiceBankFullFg;
                        AutoVoiceBankPill.ToolTip = "已内置 00~23 点默认报时语音（全套就绪），可随时在「节目单」右键替换任意整点音频";
                    }
                }
            }

            if (BtnAutoNextTrack != null)
            {
                bool hasQueue = trackCount > 0;
                bool inQueueLive = (_autoPhase == AutoBroadcastPhase.PlayingProgramQueue) && hasQueue;
                BtnAutoNextTrack.Opacity = hasQueue ? 1.0 : 0.45;
                BtnAutoNextTrack.Background = inQueueLive ? BrushAutoNextActiveBg : BrushAutoNextIdleBg;
                BtnAutoNextTrack.BorderBrush = inQueueLive ? BrushAutoNextActiveBorder : BrushAutoNextIdleBorder;
                BtnAutoNextTrack.Foreground = inQueueLive ? BrushAutoNextActiveFg : BrushAutoNextIdleFg;
            }

            if (AutoHourProgressScale != null && AutoHourProgressFill != null)
            {
                double prog = isBusyAiring ? 1.0 : Math.Max(0.0, Math.Min(1.0, (3600.0 - secToNext) / 3600.0));
                AutoHourProgressScale.ScaleX = prog;
                AutoHourProgressFill.Fill = (isBusyAiring || inPreAlert)
                    ? BrushAutoProgAir
                    : (_settings.BroadcastAutoEnabled ? BrushAutoProgOn : BrushAutoProgIdle);
            }

            if (_autoPhase == AutoBroadcastPhase.AiringTimeSignal || _autoPhase == AutoBroadcastPhase.PreparingTimeSignal)
            {
                BroadcastAutoBar.BorderBrush = BrushAutoBarBorderAir;
                AutoStatusPill.Background = BrushAutoPillAirBg;
                AutoStatusPill.BorderBrush = BrushAutoPillAirBorder;
                AutoStatusDot.Fill = BrushAutoDotAir;
                TxtAutoStatus.Foreground = BrushAutoPillAirText;
                TxtAutoStatus.Text = string.Format("报时中 · {0:00}:00", _autoTargetHour);
                AutoBeepDotsPanel.Visibility = Visibility.Visible;
                TxtAutoCountdown.Foreground = BrushAutoTextAir;
                if (_autoPhase == AutoBroadcastPhase.PreparingTimeSignal)
                    TxtAutoCountdown.Text = "准备报时音频...";
                else if (!string.IsNullOrEmpty(_autoCurrentClipStageLabel))
                    TxtAutoCountdown.Text = _autoCurrentClipStageLabel;
                else if (_lastDeckPosMs < 5950)
                    TxtAutoCountdown.Text = "六声报时中";
                else
                    TxtAutoCountdown.Text = "整点落钟!";
            }
            else if (_autoPhase == AutoBroadcastPhase.BreathingGap)
            {
                BroadcastAutoBar.BorderBrush = BrushAutoBarBorderAir;
                AutoStatusPill.Background = BrushAutoPillAirBg;
                AutoStatusPill.BorderBrush = BrushAutoPillAirBorder;
                AutoStatusDot.Fill = BrushAutoDotAir;
                TxtAutoStatus.Foreground = BrushAutoPillAirText;
                TxtAutoStatus.Text = "报时完毕 · 留白";
                AutoBeepDotsPanel.Visibility = Visibility.Visible;
                UpdateBeepDots(7000);
                double rem = Math.Max(0.0, (_autoGapEndUtc - DateTime.UtcNow).TotalSeconds);
                TxtAutoCountdown.Foreground = BrushAutoTextAir;
                TxtAutoCountdown.Text = string.Format("{0:0.0}s 后淡入 →", rem);
            }
            else if (_settings.BroadcastAutoEnabled)
            {
                BroadcastAutoBar.BorderBrush = BrushAutoBarBorderOn;
                AutoStatusPill.Background = BrushAutoPillOnBg;
                AutoStatusPill.BorderBrush = BrushAutoPillOnBorder;
                AutoStatusDot.Fill = BrushAutoDotOn;
                TxtAutoStatus.Foreground = BrushAutoPillOnText;
                TxtAutoStatus.Text = "自动播控 ON";
                AutoBeepDotsPanel.Visibility = Visibility.Collapsed;
                TxtAutoCountdown.Foreground = BrushAutoTextOn;
                TxtAutoCountdown.Text = string.Format("{0:00}:00 · {1:00}:{2:00}",
                    nextTop.Hour, secToNext / 60, secToNext % 60);
            }
            else
            {
                BroadcastAutoBar.BorderBrush = BrushAutoBarBorderIdle;
                AutoStatusPill.Background = BrushAutoPillOffBg;
                AutoStatusPill.BorderBrush = BrushAutoPillOffBorder;
                AutoStatusDot.Fill = BrushAutoDotOff;
                TxtAutoStatus.Foreground = BrushAutoPillOffText;
                TxtAutoStatus.Text = "自动报时 OFF";
                AutoBeepDotsPanel.Visibility = Visibility.Collapsed;
                TxtAutoCountdown.Foreground = BrushAutoTextMuted;
                TxtAutoCountdown.Text = string.Format("整点 {0:00}:00", nextTop.Hour);
            }
        }

        private void UpdateClipLed(HardwareJewelLed led, float level, ref int holdTicks)
        {
            if (led == null) return;
            if (level >= 0.96f)
            {
                holdTicks = 45; // ~1.5s peak hold at 30Hz
            }
            else if (holdTicks > 0)
            {
                holdTicks--;
            }
            double target = holdTicks > 0 ? Math.Min(1.0, holdTicks > 12 ? 1.0 : holdTicks / 12.0) : 0.0;
            led.Intensity = target;
        }

        private void UpdateLivePadDotPulse()
        {
            if (_lastActiveSlot >= 0 && _lastActiveSlot < _padUis.Count)
            {
                var dot = _padUis[_lastActiveSlot].LiveStatusDot;
                if (dot != null && _padUis[_lastActiveSlot].LiveStatusBadge != null &&
                    _padUis[_lastActiveSlot].LiveStatusBadge.Visibility == Visibility.Visible)
                {
                    double speed = (_lastDeckPaused || _lastDeckDuckAutoPaused) ? 0.11 : 0.22;
                    dot.Opacity = 0.42 + 0.58 * (0.5 + 0.5 * Math.Sin(_blinkTick * speed));
                }
            }
            if (_pflActiveSlot >= 0 && _pflActiveSlot != _lastActiveSlot && _pflActiveSlot < _padUis.Count)
            {
                var dot = _padUis[_pflActiveSlot].LiveStatusDot;
                if (dot != null && _padUis[_pflActiveSlot].LiveStatusBadge != null &&
                    _padUis[_pflActiveSlot].LiveStatusBadge.Visibility == Visibility.Visible)
                {
                    dot.Opacity = 0.42 + 0.58 * (0.5 + 0.5 * Math.Sin(_blinkTick * 0.13));
                }
            }
        }

        private void MeterTimer_Tick(object sender, EventArgs e)
        {
            _blinkTick++;
            // Self-heal popup trigger hit-testing in case mouse was released outside the window
            if (Mouse.LeftButton == MouseButtonState.Released)
            {
                if ((PlayQueuePopup == null || !PlayQueuePopup.IsOpen) &&
                    (_restorePlayQueueTriggerOnMouseUp || (RbPlayQueue != null && !RbPlayQueue.IsHitTestVisible)))
                {
                    _restorePlayQueueTriggerOnMouseUp = false;
                    SetPlayQueueTriggerHitTest(true);
                }
                if ((PopupAudioRouting == null || !PopupAudioRouting.IsOpen) &&
                    (_restoreRoutingTriggerOnMouseUp || (BtnToggleAudioRouting != null && (!BtnToggleAudioRouting.IsHitTestVisible || BtnToggleAudioRouting.IsChecked == true))))
                {
                    _restoreRoutingTriggerOnMouseUp = false;
                    SetRoutingTriggerHitTest(true);
                    if (BtnToggleAudioRouting != null && BtnToggleAudioRouting.IsChecked == true)
                    {
                        BtnToggleAudioRouting.IsChecked = false;
                        if (TxtRoutingBtnLabel != null) TxtRoutingBtnLabel.Text = "音频路由设置";
                        if (IconRoutingArrow != null) IconRoutingArrow.Data = Geometry.Parse("M 0.5,1.2 L 3.5,4.2 L 6.5,1.2");
                    }
                }
                if ((PopupPlayHistory == null || !PopupPlayHistory.IsOpen) &&
                    (_restoreHistoryTriggerOnMouseUp || (BtnPlayHistory != null && (!BtnPlayHistory.IsHitTestVisible || BtnPlayHistory.IsChecked == true))))
                {
                    _restoreHistoryTriggerOnMouseUp = false;
                    SetHistoryTriggerHitTest(true);
                    if (BtnPlayHistory != null && BtnPlayHistory.IsChecked == true)
                    {
                        BtnPlayHistory.IsChecked = false;
                    }
                }
            }
            UpdateBroadcastClock();
            if (!_isInSizeMoveLoop) UpdateBroadcastClockPulse();

            // Advance BreathingGap timer smoothly after hourly time signal completes
            if (_autoPhase == AutoBroadcastPhase.BreathingGap)
            {
                RefreshBroadcastAutoBarUi();
                if (DateTime.UtcNow >= _autoGapEndUtc)
                {
                    StartNextProgramTrack(useFadeIn: true);
                }
            }
            if (_hotkeys != null && (_isRunning || _captureKind != HotkeyCaptureKind.None))
            {
                _hotkeys.PollExternalControllers();
            }

            // Always poll PFL status so headphone-only preview works even when OFF AIR!
            NativeRuntimeStatus st;
            AudioEngineNative.MMM_GetStatus(out st);
            SyncPflUiFromStatus(st);
            if (!_isInSizeMoveLoop)
            {
                UpdateLivePadDotPulse();
                SyncSfxActiveButtonVisual();
            }

            // Sync live recording elapsed indicator
            if (st.RecIsRecording != 0)
            {
                _isRecordingActive = true;
                if (!_isInSizeMoveLoop)
                {
                    if (RecDot != null) RecDot.Fill = ((_blinkTick / 12) % 2 == 0) ? BrushClipActive : BrushRecDotDim;
                    if (TxtRecordState != null)
                    {
                        int sec = Math.Max(0, st.RecElapsedMs / 1000);
                        TxtRecordState.Text = string.Format("录制 {0:00}:{1:00}", sec / 60, sec % 60);
                    }
                }
            }
            else if (_isRecordingActive)
            {
                _isRecordingActive = false;
                UpdateRecordingCapsuleUi(false, 0);
            }

            if (!_isRunning) return;
            if (st.IsRunning == 0) { StopMixingCore(); return; }

            _lastDuckGain = st.CurrentDuckGain;
            _lastIsFadingOut = (st.DeckIsFadingOut != 0);
            if (!_isInSizeMoveLoop)
            {
                if (BarMic != null) BarMic.UpdateLevel(st.MicLevel);
                if (BarMusic != null) BarMusic.UpdateLevel(st.MusicLevel);
                if (BarOutput != null) BarOutput.UpdateLevel(st.OutputLevel);
                UpdateMasterPeakReadout(st.OutputLevel);
                UpdateClipLed(ClipMic, st.MicLevel, ref _clipMicHoldTicks);
                UpdateClipLed(ClipMusic, st.MusicLevel, ref _clipMusicHoldTicks);
                UpdateClipLed(ClipOutput, st.OutputLevel, ref _clipOutHoldTicks);
                UpdateDuckLedIndicator(st.IsDuckingActive != 0, st.CurrentDuckGain);
                UpdateTransportLampStates(_lastIsFadingOut && _pendingTransition == null);
            }

            // Real-time 30Hz smooth ducking sync for external loopback app headphones (zero double-ducking!)
            bool syncExtActive = ChkExternalLoopback.IsChecked == true &&
                                 GetSelectedSourceMode() == MusicSourceMode.ProcessInclude &&
                                 ChkSyncExternalVol.IsChecked == true &&
                                 _activeEngineTargetPid != 0;
            if (syncExtActive)
            {
                float wantVol = ComputeTargetExternalSessionVol(_lastDuckGain);
                if (Math.Abs(wantVol - _lastSyncedExtVol) > 0.0008f)
                {
                    SyncExternalAppVolumeToMonitor(_lastDuckGain);
                }
            }

            // Update soundboard pad progress & transport strip
            if (st.DeckIsPlaying != 0 && st.DeckActiveSlot == SpecialSlotTimeSignal)
            {
                bool enteredSpecial = (_lastDeckNativeSlot != SpecialSlotTimeSignal);
                _lastActiveSlot = -1;
                _lastDeckNativeSlot = SpecialSlotTimeSignal;
                _wasSpecialSlotPlaying = true;
                _lastDeckPaused = false;
                if (enteredSpecial) UpdateStopHotkeyLabel();
                _lastDeckPosMs = st.DeckPositionMs;
                int durMs = st.DeckDurationMs > 0 ? st.DeckDurationMs : 7056;
                _lastDeckDurMs = durMs;
                if (!string.IsNullOrEmpty(_autoCurrentClipStageLabel))
                {
                    UpdateBeepDots(7000);
                    TxtNowPlaying.Text = _autoCurrentClipNowPlaying;
                }
                else
                {
                    UpdateBeepDots(st.DeckPositionMs);
                    TxtNowPlaying.Text = string.Format("整点报时 · {0:00}点整（五低一高 · 第 6 声准点落 00 秒 / 说话自动闪避）", _autoTargetHour);
                }
                TxtNowTime.Text = string.Format("{0} / {1}", FormatMs(st.DeckPositionMs), FormatMs(durMs));
                if (TxtNowRemaining != null) TxtNowRemaining.Text = string.Format("剩余 {0}", FormatMs(Math.Max(0, durMs - st.DeckPositionMs)));
                TransportWaveform.Peaks = null;
                TransportWaveform.SetState(durMs > 0 ? (double)st.DeckPositionMs / durMs : 0.0, 0.0, true, false, false, 0.0);
                RefreshBroadcastAutoBarUi();
            }
            else if (st.DeckIsPlaying != 0 && st.DeckActiveSlot == SpecialSlotQueueFile)
            {
                bool enteredSpecial = (_lastDeckNativeSlot != SpecialSlotQueueFile);
                bool prevPaused = _lastDeckPaused;
                _lastActiveSlot = -1;
                _lastDeckNativeSlot = SpecialSlotQueueFile;
                _wasSpecialSlotPlaying = true;
                _lastDeckPaused = (st.DeckIsPaused != 0);
                _lastDeckDuckAutoPaused = (st.DeckDuckAutoPaused != 0 && !_lastDeckPaused);
                if (enteredSpecial || prevPaused != _lastDeckPaused)
                {
                    UpdateStopHotkeyLabel();
                    UpdateSignalFlowDisplay();
                }
                _lastDeckPosMs = st.DeckPositionMs;
                int durMs = st.DeckDurationMs > 0 ? st.DeckDurationMs : _activeQueueFileDurMs;
                _lastDeckDurMs = durMs;
                TxtNowPlaying.Text = string.Format("{0} · {1}",
                    _lastDeckPaused ? "已暂停 · 队列连播" : (_lastDeckDuckAutoPaused ? "闪避暂停 · 队列连播" : "队列连播"),
                    _activeQueueTrackName);
                TxtNowTime.Text = string.Format("{0} / {1}", FormatMs(st.DeckPositionMs), FormatMs(durMs));
                if (TxtNowRemaining != null) TxtNowRemaining.Text = string.Format("剩余 {0}", FormatMs(Math.Max(0, durMs - st.DeckPositionMs)));
                TransportWaveform.Peaks = null;
                TransportWaveform.SetState(durMs > 0 ? (double)st.DeckPositionMs / durMs : 0.0, 0.0, true, _lastDeckPaused, false, 0.0);

                // V-shaped sequential fade-out -> breath -> fade-in to next item in queue (zero overlap)
                bool hasNextQueued = (GetSelectedDeckPlayMode() == 3 && _playQueue.Count > 0);
                int fadeHalfMs = GetSequentialFadeHalfMs();
                if (hasNextQueued && !_lastDeckPaused && !_lastDeckDuckAutoPaused &&
                    fadeHalfMs > 0 && durMs > 4000 && st.DeckIsFadingOut == 0 && _pendingTransition == null &&
                    _activeQueueFileCrossfadedId != _activeQueueFileInstanceId)
                {
                    int remMs = Math.Max(0, durMs - st.DeckPositionMs);
                    if (remMs <= fadeHalfMs)
                    {
                        _activeQueueFileCrossfadedId = _activeQueueFileInstanceId;
                        _queueFileAdvancePending = false;
                        BeginSequentialTransition(new PendingDeckTransition
                        {
                            Kind = PendingTransitionKind.PlayQueueNext,
                            FadeInMs = fadeHalfMs
                        }, fadeHalfMs, _playQueue[0].DisplayName);
                    }
                }
            }
            else if (st.DeckIsPlaying != 0 && st.DeckActiveSlot == SpecialSlotFolderTrack)
            {
                bool enteredSpecial = (_lastDeckNativeSlot != SpecialSlotFolderTrack);
                bool prevPaused = _lastDeckPaused;
                _lastActiveSlot = -1;
                _lastDeckNativeSlot = SpecialSlotFolderTrack;
                _wasSpecialSlotPlaying = true;
                _lastDeckPaused = (st.DeckIsPaused != 0);
                _lastDeckDuckAutoPaused = (st.DeckDuckAutoPaused != 0 && !_lastDeckPaused);
                if (enteredSpecial || prevPaused != _lastDeckPaused)
                {
                    UpdateStopHotkeyLabel();
                    UpdateSignalFlowDisplay();
                }
                _lastDeckPosMs = st.DeckPositionMs;
                int durMs = st.DeckDurationMs > 0 ? st.DeckDurationMs : _autoFolderDurMs;
                _lastDeckDurMs = durMs;
                TxtNowPlaying.Text = string.Format("{0} · {1}",
                    _lastDeckPaused ? "已暂停 · 节目单" : (_lastDeckDuckAutoPaused ? "闪避暂停 · 节目单" : "节目单连播"),
                    _autoActiveFolderTrackName);
                TxtNowTime.Text = string.Format("{0} / {1}", FormatMs(st.DeckPositionMs), FormatMs(durMs));
                if (TxtNowRemaining != null) TxtNowRemaining.Text = string.Format("剩余 {0}", FormatMs(Math.Max(0, durMs - st.DeckPositionMs)));
                TransportWaveform.Peaks = null;
                TransportWaveform.SetState(durMs > 0 ? (double)st.DeckPositionMs / durMs : 0.0, 0.0, true, _lastDeckPaused, false, 0.0);

                // V-shaped sequential fade-out -> breath -> fade-in to next folder track (zero overlap)
                bool hasNextFolderTrack = _settings.BroadcastPlaylistLoop || _settings.BroadcastPlaylistShuffle || (_autoQueueCursor + 1 < _autoFolderTrackCount);
                int fadeHalfMs = GetSequentialFadeHalfMs();
                if (hasNextFolderTrack && !_lastDeckPaused && !_lastDeckDuckAutoPaused &&
                    fadeHalfMs > 0 && durMs > 4000 && st.DeckIsFadingOut == 0 && _pendingTransition == null &&
                    _autoFolderCrossfadedId != _autoFolderInstanceId)
                {
                    int remMs = Math.Max(0, durMs - st.DeckPositionMs);
                    if (remMs <= fadeHalfMs)
                    {
                        _autoFolderCrossfadedId = _autoFolderInstanceId;
                        _autoFolderAdvancePending = false;
                        BeginSequentialTransition(new PendingDeckTransition
                        {
                            Kind = PendingTransitionKind.AutoNextProgramTrack,
                            FadeInMs = fadeHalfMs,
                            PreserveAutoQueue = true
                        }, fadeHalfMs, "下一首节目单曲目");
                    }
                }
            }
            else if (st.DeckIsPlaying != 0 && st.DeckActiveSlot >= 0 && st.DeckActiveSlot < _settings.SongSlots.Count)
            {
                _lastActiveSlot = st.DeckActiveSlot;
                _lastDeckNativeSlot = st.DeckActiveSlot;
                _wasSpecialSlotPlaying = false;
                _lastPlayedSlot = st.DeckActiveSlot;
                bool prevPaused = _lastDeckPaused;
                _lastDeckPaused = (st.DeckIsPaused != 0);
                _lastDeckDuckAutoPaused = (st.DeckDuckAutoPaused != 0 && !_lastDeckPaused);
                if (prevPaused != _lastDeckPaused)
                {
                    UpdateStopHotkeyLabel();
                    UpdateSignalFlowDisplay();
                }
                _lastDeckPosMs = st.DeckPositionMs;
                var activeSlotCfg = _settings.SongSlots[st.DeckActiveSlot];
                if (st.DeckDurationMs > 0 && activeSlotCfg.DurationMs != st.DeckDurationMs)
                {
                    activeSlotCfg.DurationMs = st.DeckDurationMs;
                }
                int effDur = st.DeckDurationMs > 0 ? st.DeckDurationMs : activeSlotCfg.DurationMs;
                int effEndMs = GetEffectiveEndMs(activeSlotCfg, effDur);
                int effRangeDur = GetEffectiveDurationMs(activeSlotCfg, effDur);
                _lastDeckDurMs = effDur;

                UpdatePadHighlights(st.DeckActiveSlot, _lastDeckPaused, st.DeckPositionMs, effDur);
                TxtNowPlaying.Text = string.Format("{0} [{1:00}] {2}",
                    _lastDeckPaused ? "已暂停" : (_lastDeckDuckAutoPaused ? "闪避暂停" : "正在播放"),
                    st.DeckActiveSlot + 1,
                    activeSlotCfg.DisplayName);

                if (!TransportWaveform.IsDragging && !TransportWaveform.IsTrimDragging && !IsSlotTrimDragging(st.DeckActiveSlot))
                {
                    int effPos = Math.Max(0, Math.Min(effRangeDur, st.DeckPositionMs - Math.Max(0, activeSlotCfg.StartPositionMs)));
                    TxtNowTime.Text = string.Format("{0} / {1}", FormatMs(effPos), FormatMs(effRangeDur));
                    if (TxtNowRemaining != null)
                    {
                        int remMs = Math.Max(0, effEndMs - st.DeckPositionMs);
                        TxtNowRemaining.Text = string.Format("剩余 {0}", FormatMs(remMs));
                    }
                }
                byte[] activePeaks = null;
                _waveformCache.TryGetValue(st.DeckActiveSlot, out activePeaks);
                if (TransportWaveform.Peaks != activePeaks) TransportWaveform.Peaks = activePeaks;
                if (!TransportWaveform.IsTrimDragging)
                {
                    bool hasLiveTrim = (_liveTrimPreviewSlot == st.DeckActiveSlot && IsSlotTrimDragging(st.DeckActiveSlot));
                    TransportWaveform.SetState(
                        effDur > 0 ? (double)st.DeckPositionMs / effDur : 0.0,
                        hasLiveTrim ? _liveTrimPreviewStartRatio : (effDur > 0 ? (double)activeSlotCfg.StartPositionMs / effDur : 0.0),
                        true, _lastDeckPaused, false,
                        effDur > 0 ? (double)activeSlotCfg.IntroEndMs / effDur : 0.0,
                        hasLiveTrim ? _liveTrimPreviewEndRatio : GetTrimEndRatio(activeSlotCfg, effDur));
                }
                UpdateIntroCountdownUi(activeSlotCfg, st.DeckPositionMs);

                // Priority: Broadcast Auto Queue > User Play Queue (mode 3, non-empty) > List Auto-Advance (mode 2)
                bool inAutoQueue = (_autoPhase == AutoBroadcastPhase.PlayingProgramQueue && _settings.BroadcastPlaylistSource == 0);
                bool inUserPlayQueue = !inAutoQueue && (GetSelectedDeckPlayMode() == 3 && _playQueue.Count > 0);
                if ((inAutoQueue || inUserPlayQueue || GetSelectedDeckPlayMode() == 2) && !_lastDeckPaused && !_lastDeckDuckAutoPaused && st.DeckIsFadingOut == 0 && _pendingTransition == null)
                {
                    int remMs = Math.Max(0, effEndMs - st.DeckPositionMs);
                    int fadeHalfMs = GetSequentialFadeHalfMs();
                    // Always arm EOF fallback so short tracks (<= 4.0s) or VBR early EOF still auto-advance cleanly
                    _autoAdvanceOnEofPending = true;
                    _eofNextSlotToPlay = inAutoQueue ? -99 : (inUserPlayQueue ? -98 : FindNextLoadedSlot(st.DeckActiveSlot));

                    if (fadeHalfMs > 0 && effRangeDur > 4000 && remMs <= fadeHalfMs && _autoAdvancedPlayId != _playInstanceId)
                    {
                        if (inAutoQueue)
                        {
                            _autoAdvanceOnEofPending = false;
                            _autoAdvancedPlayId = _playInstanceId;
                            BeginSequentialTransition(new PendingDeckTransition
                            {
                                Kind = PendingTransitionKind.AutoNextProgramTrack,
                                FadeInMs = fadeHalfMs,
                                PreserveAutoQueue = true
                            }, fadeHalfMs, "下一首节目单曲目");
                        }
                        else if (inUserPlayQueue)
                        {
                            _autoAdvanceOnEofPending = false;
                            _autoAdvancedPlayId = _playInstanceId;
                            BeginSequentialTransition(new PendingDeckTransition
                            {
                                Kind = PendingTransitionKind.PlayQueueNext,
                                FadeInMs = fadeHalfMs
                            }, fadeHalfMs, _playQueue[0].DisplayName);
                        }
                        else
                        {
                            int nextSlot = FindNextLoadedSlot(st.DeckActiveSlot);
                            if (nextSlot >= 0 && nextSlot != st.DeckActiveSlot)
                            {
                                _autoAdvanceOnEofPending = false;
                                _autoAdvancedPlayId = _playInstanceId;
                                BeginSequentialTransition(new PendingDeckTransition
                                {
                                    Kind = PendingTransitionKind.Slot,
                                    SlotIndex = nextSlot,
                                    StartMs = Math.Max(0, _settings.SongSlots[nextSlot].StartPositionMs),
                                    FadeInMs = fadeHalfMs
                                }, fadeHalfMs, string.Format("[{0:00}] {1}", nextSlot + 1, _settings.SongSlots[nextSlot].DisplayName));
                            }
                        }
                    }
                }
                else if (_pendingTransition == null)
                {
                    _autoAdvanceOnEofPending = false;
                }
            }
            else if (_pendingTransition != null)
            {
                if (!_isRunning || _isMasterMuted)
                {
                    ClearPendingTransition();
                    ResetTransportUiToIdle();
                }
                else if (_pendingTransitionReadyUtc == DateTime.MinValue)
                {
                    _pendingTransitionReadyUtc = DateTime.UtcNow.AddMilliseconds(SequentialBreathGapMs);
                    if (_pendingTransition.Kind == PendingTransitionKind.Slot &&
                        _pendingTransition.SlotIndex >= 0 && _pendingTransition.SlotIndex < _settings.SongSlots.Count)
                    {
                        TxtNowPlaying.Text = string.Format("换气过渡中 · 即将淡入 [{0:00}] {1}",
                            _pendingTransition.SlotIndex + 1, _settings.SongSlots[_pendingTransition.SlotIndex].DisplayName);
                    }
                    else if (_pendingTransition.Kind == PendingTransitionKind.PlayQueueNext && _playQueue.Count > 0)
                    {
                        TxtNowPlaying.Text = "换气过渡中 · 即将淡入下一首待播：" + _playQueue[0].DisplayName;
                    }
                    else
                    {
                        TxtNowPlaying.Text = "换气过渡中 · 即将淡入下一首节目单曲目";
                    }
                    TxtNowTime.Text = "00:00 / 00:00";
                    if (TxtNowRemaining != null) TxtNowRemaining.Text = "即将淡入";
                }
                else if (DateTime.UtcNow >= _pendingTransitionReadyUtc)
                {
                    var pending = _pendingTransition;
                    ClearPendingTransition();
                    ExecutePendingTransition(pending);
                }
            }
            else if (_autoPendingBroadcastSteps.Count > 0 && _isRunning && !_isMasterMuted)
            {
                bool startedNext = false;
                while (_autoPendingBroadcastSteps.Count > 0 && !startedNext)
                {
                    var step = _autoPendingBroadcastSteps.Dequeue();
                    if (step == null || string.IsNullOrEmpty(step.FilePath) || !File.Exists(step.FilePath)) continue;
                    float stepGain = GetAuxTrackLoudnessGain(step.FilePath);
                    string stepErr;
                    if (AudioEngineNative.DeckPlayFileTrim(SpecialSlotTimeSignal, step.FilePath, 0, 0, false, stepGain, 0, out stepErr))
                    {
                        startedNext = true;
                        _lastSpecialFilePath = step.FilePath;
                        _autoCurrentClipStageLabel = step.StageLabel ?? "整点语音中";
                        _autoCurrentClipNowPlaying = step.NowPlayingText ?? string.Format("整点报时 · {0:00}点整", _autoTargetHour);
                        _lastDeckNativeSlot = SpecialSlotTimeSignal;
                        _wasSpecialSlotPlaying = true;
                        _lastDeckPaused = false;
                        UpdateBeepDots(7000);
                        UpdateStopHotkeyLabel();
                        RefreshBroadcastAutoBarUi();
                        TxtNowPlaying.Text = _autoCurrentClipNowPlaying;
                    }
                    else
                    {
                        TxtFooterStatus.Text = string.Format("播报段「{0}」播放失败：{1}", step.StageLabel, stepErr);
                    }
                }
                if (!startedNext)
                {
                    _autoCurrentClipStageLabel = string.Empty;
                    _autoCurrentClipNowPlaying = string.Empty;
                    if (_autoPhase == AutoBroadcastPhase.AiringTimeSignal)
                    {
                        double gapSec = Math.Max(0.0, _settings.BroadcastGapSeconds);
                        if (gapSec <= 0.05) StartNextProgramTrack(useFadeIn: true);
                        else
                        {
                            _autoPhase = AutoBroadcastPhase.BreathingGap;
                            _autoGapEndUtc = DateTime.UtcNow.AddSeconds(gapSec);
                            RefreshBroadcastAutoBarUi();
                            UpdateSignalFlowDisplay();
                        }
                    }
                    else if (_wasSpecialSlotPlaying)
                    {
                        ResetTransportUiToIdle();
                    }
                }
            }
            else if (_autoPhase == AutoBroadcastPhase.AiringTimeSignal)
            {
                _autoCurrentClipStageLabel = string.Empty;
                _autoCurrentClipNowPlaying = string.Empty;
                // Time signal (+ voice + optional bumper) finished -> enter natural breathing gap
                double gapSec = Math.Max(0.0, _settings.BroadcastGapSeconds);
                if (gapSec <= 0.05)
                {
                    StartNextProgramTrack(useFadeIn: true);
                }
                else
                {
                    _autoPhase = AutoBroadcastPhase.BreathingGap;
                    _autoGapEndUtc = DateTime.UtcNow.AddSeconds(gapSec);
                    TxtNowPlaying.Text = string.Format("整点报时结束 · 自然留白 {0:0.0}秒后淡入切歌", gapSec);
                    RefreshBroadcastAutoBarUi();
                    UpdateSignalFlowDisplay();
                }
            }
            else if (_queueFileAdvancePending && _lastDeckNativeSlot == SpecialSlotQueueFile && GetSelectedDeckPlayMode() == 3 && _playQueue.Count > 0)
            {
                _queueFileAdvancePending = false;
                StartNextPlayQueueItem(useFadeIn: false);
            }
            else if (_autoFolderAdvancePending && _autoPhase == AutoBroadcastPhase.PlayingProgramQueue)
            {
                _autoFolderAdvancePending = false;
                StartNextProgramTrack(useFadeIn: false);
            }
            else if (_wasSpecialSlotPlaying)
            {
                bool continueListFromQueueFile = (_lastDeckNativeSlot == SpecialSlotQueueFile && _queueFileAdvancePending && GetSelectedDeckPlayMode() == 2);
                _queueFileAdvancePending = false;
                ResetTransportUiToIdle();
                if (continueListFromQueueFile)
                {
                    int firstLoaded = FindNextLoadedSlot(-1);
                    if (firstLoaded >= 0) TriggerSlot(firstLoaded, forceRestart: true);
                }
            }
            else if (_lastActiveSlot >= 0)
            {
                bool shouldAutoQueue = _autoAdvanceOnEofPending && _eofNextSlotToPlay == -99 && _autoPhase == AutoBroadcastPhase.PlayingProgramQueue;
                bool shouldUserQueue = _autoAdvanceOnEofPending && _eofNextSlotToPlay == -98 && GetSelectedDeckPlayMode() == 3 && _playQueue.Count > 0;
                bool shouldAutoNext = _autoAdvanceOnEofPending && GetSelectedDeckPlayMode() == 2 && _eofNextSlotToPlay >= 0;
                int nextIdx = _eofNextSlotToPlay;
                _autoAdvanceOnEofPending = false;
                _eofNextSlotToPlay = -1;

                ResetTransportUiToIdle();

                if (shouldAutoQueue)
                {
                    StartNextProgramTrack(useFadeIn: false);
                }
                else if (shouldUserQueue)
                {
                    StartNextPlayQueueItem(useFadeIn: false);
                }
                else if (shouldAutoNext && nextIdx >= 0 && nextIdx < _settings.SongSlots.Count)
                {
                    TriggerSlot(nextIdx, forceRestart: true);
                }
            }

            // Periodically keep external loopback app's session volume synced to local monitor (~1s)
            _extVolSyncTicks++;
            if (_extVolSyncTicks >= 30)
            {
                _extVolSyncTicks = 0;
                if (ChkExternalLoopback.IsChecked == true &&
                    GetSelectedSourceMode() == MusicSourceMode.ProcessInclude &&
                    ChkSyncExternalVol.IsChecked == true)
                {
                    SyncExternalAppVolumeToMonitor();
                }
            }

            // Periodically sync actual Windows default input device (~1.5s) so banner never lies
            _defaultMicPollTicks++;
            if (_defaultMicPollTicks >= 45)
            {
                _defaultMicPollTicks = 0;
                string curDefId = AudioEngineNative.GetDefaultDeviceId(true);
                if (!string.Equals(curDefId, _lastObservedDefaultMicId, StringComparison.OrdinalIgnoreCase))
                {
                    _lastObservedDefaultMicId = curDefId ?? string.Empty;
                    for (int i = 0; i < _micDevices.Count; i++)
                    {
                        _micDevices[i].IsDefault = !string.IsNullOrEmpty(curDefId) &&
                            string.Equals(_micDevices[i].Id, curDefId, StringComparison.OrdinalIgnoreCase);
                    }
                    UpdateNoticeBanner();
                }
            }

            // Watchdog for external loopback process restart
            _watchdogTickCount++;
            if (_watchdogTickCount >= 75 && ChkExternalLoopback.IsChecked == true)
            {
                _watchdogTickCount = 0;
                var mode = GetSelectedSourceMode();
                if (mode == MusicSourceMode.ProcessInclude || mode == MusicSourceMode.ProcessExclude)
                {
                    bool dead = _activeEngineTargetPid == 0;
                    if (!dead)
                    {
                        try { using (var p = System.Diagnostics.Process.GetProcessById((int)_activeEngineTargetPid)) dead = p.HasExited; }
                        catch { dead = true; }
                    }
                    if (dead) RefreshProcesses();
                }
            }
        }

        private void ShowToast(string title, string desc, bool success)
        {
            if (_toastTimer == null)
            {
                _toastTimer = new DispatcherTimer();
                _toastTimer.Tick += (s, e) =>
                {
                    _toastTimer.Stop();
                    var fade = new DoubleAnimation(ToastOverlayWrap.Opacity, 0.0, TimeSpan.FromMilliseconds(350));
                    fade.Completed += (s2, e2) => { if (ToastOverlayWrap.Opacity <= 0.01) ToastOverlayWrap.Visibility = Visibility.Collapsed; };
                    ToastOverlayWrap.BeginAnimation(UIElement.OpacityProperty, fade);
                };
            }
            else _toastTimer.Stop();

            if (success)
            {
                ToastOverlay.Background = FreezeBrush(Color.FromRgb(31, 54, 46));
                ToastOverlay.BorderBrush = FreezeBrush(Color.FromRgb(22, 163, 74));
                ToastIconBadge.Background = FreezeBrush(Color.FromRgb(22, 163, 74));
                TxtToastIcon.Text = "✓";
                TxtToastIcon.Foreground = Brushes.White;
            }
            else
            {
                ToastOverlay.Background = FreezeBrush(Color.FromRgb(30, 41, 59));
                ToastOverlay.BorderBrush = FreezeBrush(Color.FromRgb(59, 130, 246));
                ToastIconBadge.Background = FreezeBrush(Color.FromRgb(37, 99, 235));
                TxtToastIcon.Text = "↺";
                TxtToastIcon.Foreground = Brushes.White;
            }
            TxtToastTitle.Text = title;
            TxtToastDesc.Text = desc;
            ToastOverlayWrap.Visibility = Visibility.Visible;
            ToastOverlayWrap.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(ToastOverlayWrap.Opacity, 1.0, TimeSpan.FromMilliseconds(180)));
            _toastTimer.Interval = TimeSpan.FromMilliseconds(4200);
            _toastTimer.Start();
        }

        // =================== UI Event Handlers ===================

        private string GetRecordingsDirectory()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string dir = Path.Combine(baseDir, "Recordings");
            try
            {
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                string probe = Path.Combine(dir, ".write_test");
                using (File.Create(probe)) { }
                File.Delete(probe);
                return dir;
            }
            catch
            {
                string fallback = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "LiveDeck", "Recordings");
                if (!Directory.Exists(fallback)) Directory.CreateDirectory(fallback);
                return fallback;
            }
        }

        private void UpdateRecordingCapsuleUi(bool recording, int elapsedMs)
        {
            if (recording)
            {
                int sec = Math.Max(0, elapsedMs / 1000);
                if (TxtRecordState != null)
                {
                    TxtRecordState.Text = string.Format("录制 {0:00}:{1:00}", sec / 60, sec % 60);
                    TxtRecordState.Foreground = FreezeBrush(Color.FromRgb(185, 28, 28));
                }
                if (RecDot != null) RecDot.Fill = ((_blinkTick / 12) % 2 == 0) ? BrushClipActive : BrushRecDotDim;
                if (RecCapsule != null)
                {
                    RecCapsule.Background = FreezeBrush(Color.FromRgb(254, 226, 226));
                    RecCapsule.BorderBrush = FreezeBrush(Color.FromRgb(220, 38, 38));
                }
                if (RecCapsuleGlow != null)
                {
                    RecCapsuleGlow.Visibility = Visibility.Visible;
                    RecCapsuleGlow.Opacity = 0.45;
                }
                if (IconRecMenuArrow != null) IconRecMenuArrow.Stroke = FreezeBrush(Color.FromRgb(185, 28, 28));
            }
            else
            {
                if (TxtRecordState != null)
                {
                    TxtRecordState.Text = "录音留档";
                    TxtRecordState.Foreground = FreezeBrush(Color.FromRgb(51, 65, 85));
                }
                if (RecDot != null) RecDot.Fill = FreezeBrush(Color.FromRgb(148, 163, 184));
                if (RecCapsule != null)
                {
                    RecCapsule.Background = (System.Windows.Media.Brush)FindResource("GrayBevelBg");
                    RecCapsule.BorderBrush = FreezeBrush(Color.FromRgb(196, 205, 219));
                }
                if (RecCapsuleGlow != null)
                {
                    RecCapsuleGlow.Opacity = 0.0;
                    RecCapsuleGlow.Visibility = Visibility.Collapsed;
                }
                if (IconRecMenuArrow != null) IconRecMenuArrow.Stroke = FreezeBrush(Color.FromRgb(71, 85, 105));
            }
        }

        private void StartArchiveRecording(bool silentStart)
        {
            if (!_isRunning)
            {
                if (!silentStart)
                {
                    TxtFooterStatus.Text = "调音台已停止，请先点击左下角「启动调音台」再开启录音留档";
                }
                return;
            }
            if (_isRecordingActive) return;

            string dir = GetRecordingsDirectory();
            string path = Path.Combine(dir, string.Format("LiveDeck_{0:yyyyMMdd_HHmmss}.m4a", DateTime.Now));
            string err;
            if (!AudioEngineNative.RecStart(path, 96000, out err))
            {
                TxtFooterStatus.Text = "启动录音留档失败：" + (err ?? "未知错误");
                return;
            }

            _isRecordingActive = true;
            _currentRecordingPath = path;
            UpdateRecordingCapsuleUi(true, 0);
            TxtFooterStatus.Text = "● 正在录制最终混音总线（AAC 96kbps .m4a）：" + Path.GetFileName(path);
        }

        private void StopArchiveRecording(bool showToast)
        {
            if (!_isRecordingActive && string.IsNullOrEmpty(_currentRecordingPath)) return;
            string savedPath = _currentRecordingPath;
            AudioEngineNative.MMM_RecStop();
            _isRecordingActive = false;
            _currentRecordingPath = string.Empty;
            UpdateRecordingCapsuleUi(false, 0);
            if (showToast && !string.IsNullOrEmpty(savedPath) && File.Exists(savedPath))
            {
                double mb = new FileInfo(savedPath).Length / (1024.0 * 1024.0);
                TxtFooterStatus.Text = string.Format("录音已保存：{0}（{1:0.00} MB）", Path.GetFileName(savedPath), mb);
                ShowToast("节目留档已安全保存", string.Format("{0}（{1:0.00} MB · AAC .m4a）", Path.GetFileName(savedPath), mb), true);
            }
        }

        private void BtnRecordArchive_Click(object sender, RoutedEventArgs e)
        {
            if (_isRecordingActive) StopArchiveRecording(showToast: true);
            else StartArchiveRecording(silentStart: false);
        }

        private void BtnRecordMenu_Click(object sender, RoutedEventArgs e)
        {
            if (BtnRecordMenu != null && BtnRecordMenu.ContextMenu != null)
            {
                BtnRecordMenu.ContextMenu.PlacementTarget = BtnRecordMenu;
                BtnRecordMenu.ContextMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
                BtnRecordMenu.ContextMenu.IsOpen = true;
            }
        }

        private void MiAutoRecordOnStart_Click(object sender, RoutedEventArgs e)
        {
            if (_settings == null || MiAutoRecordOnStart == null) return;
            _settings.AutoRecordOnStart = MiAutoRecordOnStart.IsChecked;
            SaveSettings();
            TxtFooterStatus.Text = _settings.AutoRecordOnStart
                ? "已开启「开台自动录音」：每次启动调音台将自动录制 .m4a 留档"
                : "已关闭「开台自动录音」";
        }

        private void MiOpenRecordingsFolder_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string dir = GetRecordingsDirectory();
                if (!Directory.Exists(dir)) return;
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", "\"" + dir + "\"") { UseShellExecute = false });
            }
            catch (Exception ex)
            {
                TxtFooterStatus.Text = "无法打开录音目录：" + ex.Message;
            }
        }

        private float GetSfxGain()
        {
            double mv = (SldMusicGain != null) ? Math.Max(0.0, Math.Min(1.0, SldMusicGain.Value)) : 0.7;
            return (float)Math.Max(0.45, Math.Min(1.0, Math.Sqrt(mv) * 0.90));
        }

        private void SyncSfxActiveButtonVisual()
        {
            int cur = _isRunning ? AudioEngineNative.MMM_SfxGetActiveTag() : -1;
            if (cur == _lastSfxActiveTag) return;
            _lastSfxActiveTag = cur;
            foreach (var kv in _sfxButtonsByTag)
            {
                bool active = (kv.Key == cur);
                var btn = kv.Value;
                if (active)
                {
                    btn.Background = BrushSfxFlashBg;
                    btn.BorderBrush = BrushSfxFlashBorder;
                    btn.Foreground = BrushSfxFlashText;
                    btn.FontWeight = FontWeights.SemiBold;
                }
                else
                {
                    btn.ClearValue(System.Windows.Controls.Control.BackgroundProperty);
                    btn.ClearValue(System.Windows.Controls.Control.BorderBrushProperty);
                    btn.ClearValue(System.Windows.Controls.Control.FontWeightProperty);
                    bool isUnboundPreset = (kv.Key >= 0 && kv.Key < BuiltinSfxNames.Length &&
                        (string.IsNullOrEmpty(_settings.BuiltinSfxOverrides[kv.Key]) || !File.Exists(_settings.BuiltinSfxOverrides[kv.Key])));
                    if (isUnboundPreset) btn.Foreground = BrushHintIdle;
                    else btn.ClearValue(System.Windows.Controls.Control.ForegroundProperty);
                }
            }
        }

        private void EnsureSfxSettingsInitialized()
        {
            if (_settings.BuiltinSfxOverrides == null) _settings.BuiltinSfxOverrides = new List<string>();
            while (_settings.BuiltinSfxOverrides.Count < BuiltinSfxNames.Length)
                _settings.BuiltinSfxOverrides.Add(string.Empty);
            if (_settings.CustomSfxItems == null) _settings.CustomSfxItems = new List<CustomSfxItem>();
        }

        private void TriggerPresetSfx(int presetId)
        {
            if (presetId < 0 || presetId >= BuiltinSfxNames.Length) return;
            EnsureSfxSettingsInitialized();
            string name = BuiltinSfxNames[presetId];
            string filePath = _settings.BuiltinSfxOverrides[presetId];
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
            {
                PickOverrideForBuiltinSfx(presetId);
                return;
            }
            if (!_isRunning)
            {
                TxtFooterStatus.Text = "请先点击「启动调音台」，再触发快捷音效";
                return;
            }
            if (_isMasterMuted)
            {
                TxtFooterStatus.Text = "当前处于「紧急静音」状态，请先取消紧急静音再触发音效";
                return;
            }
            string err;
            int res = AudioEngineNative.SfxPlayFile(presetId, filePath, GetSfxGain(), out err);
            SyncSfxActiveButtonVisual();
            if (res == 1)
                TxtFooterStatus.Text = string.Format("正在播放音效「{0}」（再次点击停止，不会叠加重复播放）", name);
            else if (res == 2)
                TxtFooterStatus.Text = string.Format("已停止音效「{0}」", name);
            else
                TxtFooterStatus.Text = string.Format("音效「{0}」播放失败：{1}", name, err ?? "未知错误");
        }

        private void TriggerCustomSfx(int customIdx)
        {
            EnsureSfxSettingsInitialized();
            if (customIdx < 0 || customIdx >= _settings.CustomSfxItems.Count) return;
            var item = _settings.CustomSfxItems[customIdx];
            if (string.IsNullOrEmpty(item.FilePath) || !File.Exists(item.FilePath))
            {
                TxtFooterStatus.Text = string.Format("自定义音效「{0}」文件不存在，请右键更换", item.Name);
                return;
            }
            if (!_isRunning)
            {
                TxtFooterStatus.Text = "请先点击「启动调音台」，再触发快捷音效";
                return;
            }
            if (_isMasterMuted)
            {
                TxtFooterStatus.Text = "当前处于「紧急静音」状态，请先取消紧急静音再触发音效";
                return;
            }
            string err;
            int tagId = 100 + customIdx;
            int res = AudioEngineNative.SfxPlayFile(tagId, item.FilePath, GetSfxGain(), out err);
            SyncSfxActiveButtonVisual();
            if (res == 1)
                TxtFooterStatus.Text = string.Format("正在播放自定义音效「{0}」（再次点击停止，不会叠加重复播放）", item.Name);
            else if (res == 2)
                TxtFooterStatus.Text = string.Format("已停止自定义音效「{0}」", item.Name);
            else
                TxtFooterStatus.Text = string.Format("自定义音效「{0}」播放失败：{1}", item.Name, err ?? "未知错误");
        }

        private void PickOverrideForBuiltinSfx(int presetId)
        {
            EnsureSfxSettingsInitialized();
            var dlg = new OpenFileDialog
            {
                Title = string.Format("为「{0}」选择本地音效文件（建议 1~30 秒）", BuiltinSfxNames[presetId]),
                Filter = "音频文件 (*.mp3;*.wav;*.flac;*.m4a;*.aac;*.ogg)|*.mp3;*.wav;*.flac;*.m4a;*.aac;*.ogg|所有文件 (*.*)|*.*"
            };
            if (dlg.ShowDialog(this) == true)
            {
                _settings.BuiltinSfxOverrides[presetId] = dlg.FileName;
                SaveSettings();
                RebuildSfxBar();
                TxtFooterStatus.Text = string.Format("已为「{0}」绑定音效：{1}（左键播/停，右键更换或清空）", BuiltinSfxNames[presetId], Path.GetFileName(dlg.FileName));
            }
        }

        private void AddOrReplaceCustomSfx(int replaceIdx)
        {
            EnsureSfxSettingsInitialized();
            var dlg = new OpenFileDialog
            {
                Title = replaceIdx >= 0 ? "更换自定义音效文件" : "添加自定义快捷音效（建议 1~30 秒）",
                Filter = "音频文件 (*.mp3;*.wav;*.flac;*.m4a;*.aac;*.ogg)|*.mp3;*.wav;*.flac;*.m4a;*.aac;*.ogg|所有文件 (*.*)|*.*"
            };
            if (dlg.ShowDialog(this) != true) return;
            string name = Path.GetFileNameWithoutExtension(dlg.FileName);
            if (name.Length > 6) name = name.Substring(0, 6);
            if (replaceIdx >= 0 && replaceIdx < _settings.CustomSfxItems.Count)
            {
                _settings.CustomSfxItems[replaceIdx].Name = name;
                _settings.CustomSfxItems[replaceIdx].FilePath = dlg.FileName;
            }
            else if (_settings.CustomSfxItems.Count < 4)
            {
                _settings.CustomSfxItems.Add(new CustomSfxItem { Name = name, FilePath = dlg.FileName });
            }
            SaveSettings();
            RebuildSfxBar();
            TxtFooterStatus.Text = string.Format("已加载自定义音效「{0}」（左键播/停，右键管理）", name);
        }

        private void RebuildSfxBar()
        {
            if (SfxButtonsPanel == null) return;
            EnsureSfxSettingsInitialized();
            SfxButtonsPanel.Children.Clear();
            _sfxButtonsByTag.Clear();
            _lastSfxActiveTag = -2;
            var btnStyle = (Style)FindResource("TactileGrayButton");

            for (int i = 0; i < BuiltinSfxNames.Length; i++)
            {
                int id = i;
                string label = BuiltinSfxNames[i];
                bool hasFile = !string.IsNullOrEmpty(_settings.BuiltinSfxOverrides[i]) && File.Exists(_settings.BuiltinSfxOverrides[i]);
                var btn = new System.Windows.Controls.Button
                {
                    Content = label,
                    Style = btnStyle,
                    Padding = new Thickness(8, 3, 8, 3),
                    FontSize = 11,
                    Margin = new Thickness(0, 0, 4, 0),
                    Foreground = hasFile ? BrushTextLight : BrushHintIdle,
                    ToolTip = hasFile
                        ? string.Format("左键播放/停止「{0}」（{1}）· 右键更换或清空", label, Path.GetFileName(_settings.BuiltinSfxOverrides[i]))
                        : string.Format("「{0}」暂未绑定本地音效：点击选择 .mp3/.wav 音频文件", label)
                };
                btn.Click += (s, e) => TriggerPresetSfx(id);
                _sfxButtonsByTag[id] = btn;

                var cm = new System.Windows.Controls.ContextMenu();
                var miPlay = new System.Windows.Controls.MenuItem { Header = hasFile ? ("播放 / 停止「" + label + "」") : "选择本地音频文件..." };
                miPlay.Click += (s, e) => TriggerPresetSfx(id);
                var miReplace = new System.Windows.Controls.MenuItem { Header = "替换音频文件..." };
                miReplace.Click += (s, e) => PickOverrideForBuiltinSfx(id);
                var miClear = new System.Windows.Controls.MenuItem { Header = "清空此音效", IsEnabled = hasFile };
                miClear.Click += (s, e) =>
                {
                    if (_isRunning && AudioEngineNative.MMM_SfxGetActiveTag() == id) AudioEngineNative.MMM_SfxStopAll();
                    _settings.BuiltinSfxOverrides[id] = string.Empty;
                    SaveSettings();
                    RebuildSfxBar();
                    TxtFooterStatus.Text = string.Format("已清空「{0}」音效", label);
                };
                var miStop = new System.Windows.Controls.MenuItem { Header = "停止当前音效" };
                miStop.Click += (s, e) => { AudioEngineNative.MMM_SfxStopAll(); SyncSfxActiveButtonVisual(); TxtFooterStatus.Text = "已停止当前音效"; };
                cm.Items.Add(miPlay);
                cm.Items.Add(miReplace);
                cm.Items.Add(miClear);
                cm.Items.Add(new System.Windows.Controls.Separator());
                cm.Items.Add(miStop);
                btn.ContextMenu = cm;

                SfxButtonsPanel.Children.Add(btn);
            }

            for (int c = 0; c < _settings.CustomSfxItems.Count; c++)
            {
                int ci = c;
                int tagId = 100 + c;
                var item = _settings.CustomSfxItems[c];
                var btn = new System.Windows.Controls.Button
                {
                    Content = new TextBlock
                    {
                        Text = string.IsNullOrEmpty(item.Name) ? "音效" : item.Name,
                        MaxWidth = 58,
                        TextTrimming = TextTrimming.CharacterEllipsis
                    },
                    Style = btnStyle,
                    Padding = new Thickness(7, 3, 7, 3),
                    FontSize = 11,
                    Margin = new Thickness(0, 0, 4, 0),
                    ToolTip = string.Format("自定义音效：{0}\n左键播放/停止（不重复叠加）· 右键更换或移除", item.FilePath)
                };
                btn.Click += (s, e) => TriggerCustomSfx(ci);
                _sfxButtonsByTag[tagId] = btn;

                var cm = new System.Windows.Controls.ContextMenu();
                var miPlay = new System.Windows.Controls.MenuItem { Header = "播放 / 停止" };
                miPlay.Click += (s, e) => TriggerCustomSfx(ci);
                var miChange = new System.Windows.Controls.MenuItem { Header = "更换音频文件..." };
                miChange.Click += (s, e) => AddOrReplaceCustomSfx(ci);
                var miRemove = new System.Windows.Controls.MenuItem { Header = "移除此音效" };
                miRemove.Click += (s, e) =>
                {
                    if (_isRunning && AudioEngineNative.MMM_SfxGetActiveTag() == tagId) AudioEngineNative.MMM_SfxStopAll();
                    _settings.CustomSfxItems.RemoveAt(ci);
                    SaveSettings();
                    RebuildSfxBar();
                    TxtFooterStatus.Text = "已移除自定义音效";
                };
                var miStop = new System.Windows.Controls.MenuItem { Header = "停止当前音效" };
                miStop.Click += (s, e) => { AudioEngineNative.MMM_SfxStopAll(); SyncSfxActiveButtonVisual(); TxtFooterStatus.Text = "已停止当前音效"; };
                cm.Items.Add(miPlay);
                cm.Items.Add(miChange);
                cm.Items.Add(miRemove);
                cm.Items.Add(new System.Windows.Controls.Separator());
                cm.Items.Add(miStop);
                btn.ContextMenu = cm;

                SfxButtonsPanel.Children.Add(btn);
            }

            if (_settings.CustomSfxItems.Count < 4)
            {
                var btnAdd = new System.Windows.Controls.Button
                {
                    Content = "＋自定义",
                    Style = btnStyle,
                    Padding = new Thickness(7, 3, 7, 3),
                    FontSize = 11,
                    Foreground = BrushTextIdle,
                    ToolTip = "添加本地音频为自定义快捷音效（最多 4 个，单轨播/停不重复叠加）"
                };
                btnAdd.Click += (s, e) => AddOrReplaceCustomSfx(-1);
                SfxButtonsPanel.Children.Add(btnAdd);
            }
            SyncSfxActiveButtonVisual();
        }

        private float ComputePflHeadphoneGain(int slotIndex)
        {
            double musicSlider = Math.Max(0.0, Math.Min(1.0, SldMusicGain.Value));
            double effMusic = musicSlider * musicSlider;
            double monSlider = Math.Max(0.0, Math.Min(1.0, SldMonitorGain.Value));
            double trackGain = 1.0;
            if (slotIndex >= 0 && slotIndex < _settings.SongSlots.Count)
            {
                trackGain = GetEffectiveTrackGain(_settings.SongSlots[slotIndex]);
            }
            // Exact 1:1 parity with MonitorThreadProc: monitorGain * (musicSlider^2) * trackLufsGain
            return (float)Math.Max(0.0, Math.Min(1.5, monSlider * effMusic * trackGain));
        }

        private void ToggleSlotPfl(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= _settings.SongSlots.Count) return;
            if (_pflActiveSlot == slotIndex)
            {
                StopPflPlayback();
                TxtFooterStatus.Text = string.Format("已取消 [{0:00}] 耳机预听 — 本地耳机已自动恢复监听当前直播音乐", slotIndex + 1);
                return;
            }

            var slot = _settings.SongSlots[slotIndex];
            if (string.IsNullOrEmpty(slot.FilePath) || !File.Exists(slot.FilePath))
            {
                TxtFooterStatus.Text = string.Format("槽位 [{0:00}] 暂未载入歌曲", slotIndex + 1);
                return;
            }

            int startMs = Math.Max(0, slot.StartPositionMs);
            // If this exact song is currently playing live, pull it off-air so the audience won't hear scrubbing.
            if (_lastActiveSlot == slotIndex)
            {
                startMs = Math.Max(0, _lastDeckPosMs);
                StopDeckPlayback();
            }

            var monDev = CmbMonitorDevice.SelectedItem as DeviceItem;
            string monId = (monDev != null && !string.IsNullOrEmpty(monDev.Id)) ? monDev.Id : string.Empty;
            float gain = ComputePflHeadphoneGain(slotIndex);
            string err;
            if (!AudioEngineNative.PflPlayFile(slotIndex, slot.FilePath, startMs, monId, gain, out err))
            {
                TxtFooterStatus.Text = "耳机预听启动失败：" + (err ?? "未检测到物理耳机/扬声器");
                return;
            }

            _pflActiveSlot = slotIndex;
            _lastPflPosMs = startMs;
            SyncExternalAppVolumeToMonitor(_lastDuckGain);
            UpdatePflButtonVisuals();
            UpdatePadHighlights(_lastActiveSlot, _lastDeckPaused, _lastDeckPosMs, _lastDeckDurMs);
            UpdateBottomMarkerButtons();
            TxtFooterStatus.Text = (gain <= 0.0005f)
                ? string.Format("已进入耳机预听 [{0:00}] {1}（当前「音乐输出」或「本地监听」为 0%，请调高音量试听）",
                    slotIndex + 1, slot.DisplayName)
                : ((_lastActiveSlot >= 0 && _lastActiveSlot != slotIndex)
                    ? string.Format("正在耳机预听 [{0:00}] {1} — 已自动屏蔽本地耳机中的直播音乐（观众不受影响），取消预听自动恢复",
                        slotIndex + 1, slot.DisplayName)
                    : string.Format("正在耳机预听 [{0:00}] {1} — 与正式播放音量/响度/均衡器完全一致，绝不输出给观众",
                        slotIndex + 1, slot.DisplayName));
        }

        private void StopPflPlayback()
        {
            AudioEngineNative.MMM_PflStop();
            _pflActiveSlot = -1;
            _lastPflPosMs = 0;
            SyncExternalAppVolumeToMonitor(_lastDuckGain);
            UpdatePflButtonVisuals();
            UpdatePadHighlights(_lastActiveSlot, _lastDeckPaused, _lastDeckPosMs, _lastDeckDurMs);
            UpdateBottomMarkerButtons();
        }

        private void SyncPflUiFromStatus(NativeRuntimeStatus st)
        {
            int nativeSlot = (st.PflIsPlaying != 0 && st.PflActiveSlot >= 0 && st.PflActiveSlot < _settings.SongSlots.Count)
                ? st.PflActiveSlot
                : -1;
            if (nativeSlot >= 0)
            {
                _lastPflPosMs = st.PflPositionMs;
                if (nativeSlot != _pflActiveSlot)
                {
                    _pflActiveSlot = nativeSlot;
                    UpdatePflButtonVisuals();
                    UpdatePadHighlights(_lastActiveSlot, _lastDeckPaused, _lastDeckPosMs, _lastDeckDurMs);
                }
                else
                {
                    RefreshSinglePadSeekVisual(_pflActiveSlot);
                }
            }
            else if (_pflActiveSlot != -1)
            {
                _pflActiveSlot = -1;
                _lastPflPosMs = 0;
                SyncExternalAppVolumeToMonitor(_lastDuckGain);
                UpdatePflButtonVisuals();
                UpdatePadHighlights(_lastActiveSlot, _lastDeckPaused, _lastDeckPosMs, _lastDeckDurMs);
                UpdateBottomMarkerButtons();
            }
        }

        private void UpdatePflButtonVisuals()
        {
            for (int i = 0; i < _padUis.Count; i++)
            {
                var ui = _padUis[i];
                if (ui.BtnPfl == null || ui.TxtPfl == null) continue;
                bool active = (i == _pflActiveSlot);
                SolidColorBrush iconBrush = active ? BrushPflLitText : BrushIconDark;
                if (active)
                {
                    ui.BtnPfl.Background = BrushPflLitBg;
                    ui.BtnPfl.BorderBrush = BrushPflLitBorder;
                    ui.TxtPfl.Text = "预听中";
                    ui.TxtPfl.Foreground = BrushPflLitText;
                    ui.TxtPfl.FontWeight = FontWeights.Bold;
                    ConsoleLamp.SetGlowBrush(ui.BtnPfl, BrushLampAmberGlow);
                    ConsoleLamp.SetGlowOpacity(ui.BtnPfl, 0.65);
                }
                else
                {
                    ui.BtnPfl.ClearValue(System.Windows.Controls.Control.BackgroundProperty);
                    ui.BtnPfl.ClearValue(System.Windows.Controls.Control.BorderBrushProperty);
                    ui.TxtPfl.Text = "预听";
                    ui.TxtPfl.Foreground = BrushTextLight;
                    ui.TxtPfl.FontWeight = FontWeights.Medium;
                    ConsoleLamp.SetGlowBrush(ui.BtnPfl, Brushes.Transparent);
                    ConsoleLamp.SetGlowOpacity(ui.BtnPfl, 0.0);
                }
                if (ui.IconPflArch != null) ui.IconPflArch.Stroke = iconBrush;
                if (ui.IconPflCups != null) ui.IconPflCups.Fill = iconBrush;
            }
        }

        private void BtnMarkCuePoint_Click(object sender, RoutedEventArgs e)
        {
            int target = _lastActiveSlot >= 0 ? _lastActiveSlot : _pflActiveSlot;
            if (target >= 0) ToggleOrSetSlotIntroPoint(target);
            else TxtFooterStatus.Text = "提示：请先播放歌曲或开启耳机预听，再点「标前奏/高潮」记录标记点";
        }

        private void BtnMarkCuePoint_RightClick(object sender, MouseButtonEventArgs e)
        {
            int target = _lastActiveSlot >= 0 ? _lastActiveSlot : _pflActiveSlot;
            if (target < 0) return;
            var menu = BuildIntroMarkerContextMenu(target);
            menu.PlacementTarget = BtnMarkCuePoint;
            menu.IsOpen = true;
            e.Handled = true;
        }

        private void BtnFadeStop_Click(object sender, RoutedEventArgs e)
        {
            ClearPendingTransition();
            _autoAdvanceOnEofPending = false;
            _eofNextSlotToPlay = -1;
            _queueFileAdvancePending = false;
            _autoFolderAdvancePending = false;
            bool canFadeActive = (_lastActiveSlot >= 0 || _lastDeckNativeSlot == SpecialSlotFolderTrack || _lastDeckNativeSlot == SpecialSlotQueueFile || _lastDeckNativeSlot == SpecialSlotTimeSignal);
            if (canFadeActive && !_lastDeckPaused)
            {
                if (_lastDeckNativeSlot == SpecialSlotTimeSignal)
                {
                    CancelAutoBroadcastFlow(keepPlayingQueue: false);
                }
                AudioEngineNative.MMM_DeckFadeOutStop(2000);
                _lastIsFadingOut = true;
                UpdateTransportLampStates(true);
                TxtFooterStatus.Text = "↘ 正在 2.0 秒内平滑淡出并停止归零...";
            }
            else if (canFadeActive)
            {
                StopDeckPlayback();
                TxtFooterStatus.Text = "已停止歌曲并归零重置";
            }
            else
            {
                TxtFooterStatus.Text = "当前没有正在播放的歌曲";
            }
        }

        private void ChkLimiter_Changed(object sender, RoutedEventArgs e)
        {
            if (_isInitializing) return;
            bool on = ChkLimiter != null && ChkLimiter.IsChecked == true;
            double db = SldLimiterThresh != null ? SldLimiterThresh.Value : -3.0;
            if (SldLimiterThresh != null)
            {
                SldLimiterThresh.IsEnabled = on;
                SldLimiterThresh.Opacity = on ? 1.0 : 0.45;
            }
            AudioEngineNative.MMM_SetLimiterParams(on ? 1 : 0, (float)db);
            SaveSettings();
            TxtFooterStatus.Text = on
                ? string.Format("智能压限器已开启（阈值 {0:0} dB · 实时防爆音）", db)
                : "智能压限器已关闭（保留安全软限幅）";
        }

        private void SldLimiterThresh_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (TxtLimiterThresh != null)
            {
                TxtLimiterThresh.Text = string.Format("{0:0} dB", Math.Round(e.NewValue));
            }
            if (_isInitializing) return;
            bool on = ChkLimiter != null && ChkLimiter.IsChecked == true;
            AudioEngineNative.MMM_SetLimiterParams(on ? 1 : 0, (float)e.NewValue);
            SaveSettings();
        }

        private static readonly SolidColorBrush BrushCoughLitBorder = FreezeBrush(Color.FromRgb(127, 29, 29));
        private static readonly SolidColorBrush BrushCoughIdleFg = FreezeBrush(Color.FromRgb(30, 41, 59));
        private static readonly SolidColorBrush BrushCoughIdleIcon = FreezeBrush(Color.FromRgb(185, 28, 28));
        private static readonly Geometry GeoCoughMicNormal = CreateFrozenGeometry("M 6,1.5 A 2,2 0 0 1 8,3.5 V 6.5 A 2,2 0 0 1 4,6.5 V 3.5 A 2,2 0 0 1 6,1.5 Z M 2.5,6.2 A 3.5,3.5 0 0 0 9.5,6.2 M 6,9.7 V 11.5");
        private static readonly Geometry GeoCoughMicMuted = CreateFrozenGeometry("M 1.5,1.5 L 10.5,10.5 M 6,1.5 A 2,2 0 0 1 8,3.5 V 6 M 4,4 V 6.5 A 2,2 0 0 0 6,8.5 A 2,2 0 0 0 7.2,8.1 M 2.5,6.2 A 3.5,3.5 0 0 0 8.2,9 M 6,9.7 V 11.5");

        private static Geometry CreateFrozenGeometry(string pathData)
        {
            var g = Geometry.Parse(pathData);
            g.Freeze();
            return g;
        }

        private void BtnCoughMute_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            _isCoughMuted = true;
            AudioEngineNative.MMM_SetMicMute(1);
            if (BtnCoughMute != null)
            {
                BtnCoughMute.CaptureMouse();
                BtnCoughMute.Background = BrushLampStopLitBg;
                BtnCoughMute.BorderBrush = BrushCoughLitBorder;
                ConsoleLamp.SetGlowBrush(BtnCoughMute, BrushLampRedGlow);
                ConsoleLamp.SetGlowOpacity(BtnCoughMute, 0.72);
            }
            if (TxtCoughMute != null)
            {
                TxtCoughMute.Text = "静音中 (松开恢复)";
                TxtCoughMute.Foreground = Brushes.White;
            }
            if (CoughMuteLed != null) CoughMuteLed.Fill = Brushes.White;
            if (IconCoughMute != null)
            {
                IconCoughMute.Data = GeoCoughMicMuted;
                IconCoughMute.Stroke = Brushes.White;
            }
            TxtFooterStatus.Text = "咳嗽键生效：麦克风已静音（观众与耳返均听不到，且不触发闪避，松开恢复）";
            UpdateSignalFlowDisplay();
            e.Handled = true;
        }

        private void BtnCoughMute_PreviewMouseUp(object sender, MouseButtonEventArgs e)
        {
            ReleaseCoughMute(true);
            e.Handled = true;
        }

        private void BtnCoughMute_LostMouseCapture(object sender, System.Windows.Input.MouseEventArgs e)
        {
            ReleaseCoughMute(true);
        }

        private void ReleaseCoughMute(bool updateFooter)
        {
            if (!_isCoughMuted) return;
            _isCoughMuted = false;
            AudioEngineNative.MMM_SetMicMute(0);
            if (BtnCoughMute != null && BtnCoughMute.IsMouseCaptured)
            {
                BtnCoughMute.ReleaseMouseCapture();
            }
            ResetCoughMuteUi();
            UpdateSignalFlowDisplay();
            if (updateFooter)
            {
                TxtFooterStatus.Text = "已松开咳嗽键，麦克风恢复正常输出";
            }
        }

        private void ResetCoughMuteUi()
        {
            if (TxtCoughMute != null)
            {
                TxtCoughMute.Text = "咳嗽键 (按住静音)";
                TxtCoughMute.Foreground = BrushCoughIdleFg;
            }
            if (CoughMuteLed != null) CoughMuteLed.Fill = BrushClipActive;
            if (IconCoughMute != null)
            {
                IconCoughMute.Data = GeoCoughMicNormal;
                IconCoughMute.Stroke = BrushCoughIdleIcon;
            }
            if (BtnCoughMute != null)
            {
                BtnCoughMute.ClearValue(System.Windows.Controls.Control.BackgroundProperty);
                BtnCoughMute.ClearValue(System.Windows.Controls.Control.BorderBrushProperty);
                ConsoleLamp.SetGlowBrush(BtnCoughMute, Brushes.Transparent);
                ConsoleLamp.SetGlowOpacity(BtnCoughMute, 0.0);
            }
        }

        private void BtnToggleRun_Click(object sender, RoutedEventArgs e)
        {
            if (_isRunning) StopMixingCore();
            else StartMixingCore(silent: false);
        }

        private void ModeRadio_Checked(object sender, RoutedEventArgs e)
        {
            if (_isInitializing || _isSettingMuteMode) return;
            if (_isMasterMuted)
            {
                _isMasterMuted = false;
                AudioEngineNative.MMM_SetMasterMute(0);
                if (BtnEmergencyMute != null) BtnEmergencyMute.IsChecked = false;
                UpdateOnAirPillUi();
            }
            PushMixParamsToEngine();
            SyncExternalAppVolumeToMonitor(_lastDuckGain);
            UpdateSignalFlowDisplay();
            SaveSettings();
        }

        private void MixParam_Changed(object sender, RoutedEventArgs e)
        {
            if (_isInitializing) return;
            UpdateMixParamLabels();
            PushMixParamsToEngine();
            UpdateSignalFlowDisplay();
            AudioEngineNative.MMM_PflSetGain(ComputePflHeadphoneGain(_pflActiveSlot));
            SyncExternalAppVolumeToMonitor();
            SaveSettings();
        }

        private void MonitorGain_Changed(object sender, RoutedEventArgs e)
        {
            if (_isInitializing) return;
            UpdateMixParamLabels();
            PushMonitorParamsToEngine();
            AudioEngineNative.MMM_PflSetGain(ComputePflHeadphoneGain(_pflActiveSlot));
            SyncExternalAppVolumeToMonitor();
            SaveSettings();
        }

        private void MonitorMic_Changed(object sender, RoutedEventArgs e)
        {
            if (_isInitializing) return;
            bool enable = ChkMonitorMic.IsChecked == true;
            if (enable)
            {
                var mon = CmbMonitorDevice.SelectedItem as DeviceItem;
                if (mon == null || string.IsNullOrEmpty(mon.Id))
                {
                    var pick = _monitorDevices.FirstOrDefault(d => !string.IsNullOrEmpty(d.Id) && (d.Name.Contains("耳机") || d.Name.IndexOf("Headset", StringComparison.OrdinalIgnoreCase) >= 0))
                               ?? _monitorDevices.FirstOrDefault(d => !string.IsNullOrEmpty(d.Id));
                    if (pick != null) CmbMonitorDevice.SelectedItem = pick;
                }
                else if (mon.Name.Contains("扬声器"))
                {
                    TxtFooterStatus.Text = "提示：已开启耳返，请佩戴耳机使用，避免音箱外放产生啸叫";
                }
                else
                {
                    TxtFooterStatus.Text = "已开启话筒耳返（可在耳机实时听到自己声音）";
                }
            }
            else
            {
                TxtFooterStatus.Text = "已关闭话筒耳返";
            }
            PushMonitorParamsToEngine();
            SaveSettings();
        }

        private void MonitorFollowDuck_Changed(object sender, RoutedEventArgs e)
        {
            if (_isInitializing) return;
            bool follow = ChkMonitorFollowDuck.IsChecked == true;
            AudioEngineNative.MMM_SetMonitorFollowDuck(follow ? 1 : 0);
            SyncExternalAppVolumeToMonitor(_lastDuckGain);
            SaveSettings();
            TxtFooterStatus.Text = follow
                ? "已开启：本地监听耳机将随人声闪避同步压低与淡入"
                : "已关闭：耳机里的音乐保持恒定（观众端闪避不受影响）";
        }

        private void MonitorDevice_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (_isInitializing) return;
            var mon = CmbMonitorDevice.SelectedItem as DeviceItem;
            string monId = mon != null ? mon.Id : string.Empty;
            if (_isRunning)
            {
                AudioEngineNative.MMM_UpdateMonitorDevice(monId);
            }
            TxtFooterStatus.Text = string.IsNullOrEmpty(monId)
                ? "已关闭本地监听"
                : string.Format("本地监听已切换至：{0}", mon.Name);
            SaveSettings();
        }

        private void MainAudioDevice_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (_isInitializing) return;
            UpdateSignalFlowDisplay();
            SaveSettings();
            if (_isRunning)
            {
                var activeSlot = _lastActiveSlot;
                bool hadSpecial = _wasSpecialSlotPlaying;
                ClearPendingTransition();
                CancelAutoBroadcastFlow(keepPlayingQueue: false);
                if (hadSpecial) ResetTransportUiToIdle();
                AudioEngineNative.MMM_Stop();
                if (StartMixingCore(silent: true))
                {
                    TxtFooterStatus.Text = "已实时切换音频设备并重启混音";
                    if (activeSlot >= 0 && activeSlot < _settings.SongSlots.Count && !string.IsNullOrEmpty(_settings.SongSlots[activeSlot].FilePath))
                    {
                        TriggerSlot(activeSlot, forceRestart: true);
                    }
                }
            }
        }

        private void DspOption_Changed(object sender, RoutedEventArgs e)
        {
            if (_isInitializing) return;
            UpdateNoiseGateUi();
            PushDspOptionsToEngine();
            SaveSettings();
        }

        private void Setting_Changed(object sender, RoutedEventArgs e)
        {
            if (_isInitializing) return;
            RegisterHotkeysIfEnabled();
            SaveSettings();
        }

        private void AutoSwitchMic_Changed(object sender, RoutedEventArgs e)
        {
            if (_isInitializing) return;
            SaveSettings();
            if (_isRunning)
            {
                if (ChkAutoSwitchMic.IsChecked == true) TakeOverDefaultMicForCable();
                else if (RestoreDefaultMicIfTakenOver())
                {
                    RefreshDevices();
                    ShowToast("已切回原默认麦克风", string.Format("默认输入已切回「{0}」", GetDisplayOriginalMicName()), false);
                }
            }
            var curDefMic = _micDevices.FirstOrDefault(d => d.IsDefault);
            _lastObservedDefaultMicId = curDefMic != null ? curDefMic.Id : AudioEngineNative.GetDefaultDeviceId(true);
            UpdateNoticeBanner();
        }

        private void ExternalLoopback_Changed(object sender, RoutedEventArgs e)
        {
            if (_isInitializing) return;
            bool enabled = ChkExternalLoopback.IsChecked == true;
            if (!enabled)
            {
                _isExtLoopbackPflOnly = false;
                AudioEngineNative.MMM_SetLoopbackToAir(1);
            }
            SyncExternalLoopbackHostMode(autoOpenGlass: enabled);
            UpdateExtLoopbackPflVisual();
            HotSwapMusicSourceIfRunning();
            SyncExternalAppVolumeToMonitor();
            UpdateSignalFlowDisplay();
            SaveSettings();
        }

        private void SyncExternalVol_Changed(object sender, RoutedEventArgs e)
        {
            if (_isInitializing) return;
            SyncExternalAppVolumeToMonitor();
            SaveSettings();
            TxtFooterStatus.Text = (ChkSyncExternalVol.IsChecked == true)
                ? "已开启：本地监听将直接控制所选音乐软件在你耳机里的音量（观众端音量不变）"
                : "已关闭并恢复该软件原有音量";
        }

        private void SourceMode_Checked(object sender, RoutedEventArgs e)
        {
            if (_isInitializing) return;
            bool useDev = RbSrcDevice.IsChecked == true;
            CmbProcessSource.Visibility = useDev ? Visibility.Collapsed : Visibility.Visible;
            BtnRefreshProcs.Visibility = useDev ? Visibility.Collapsed : Visibility.Visible;
            CmbLoopbackDevice.Visibility = useDev ? Visibility.Visible : Visibility.Collapsed;
            ChkSyncExternalVol.Visibility = (RbSrcInclude.IsChecked == true) ? Visibility.Visible : Visibility.Collapsed;
            UpdateExternalLoopbackSummaryText();
            HotSwapMusicSourceIfRunning();
            SyncExternalAppVolumeToMonitor();
            SaveSettings();
        }

        private void MusicTarget_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (_isInitializing) return;
            UpdateExternalLoopbackSummaryText();
            HotSwapMusicSourceIfRunning();
            UpdateSignalFlowDisplay();
            SaveSettings();
        }

        private void DeviceSelection_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (_isInitializing) return;
            UpdateSignalFlowDisplay();
            SaveSettings();
        }

        private void CmbProcessSource_DropDownOpened(object sender, EventArgs e) => RefreshProcesses();
        private void BtnRefreshDevices_Click(object sender, RoutedEventArgs e) { RefreshDevices(); RefreshProcesses(); }
        private void BtnRefreshProcs_Click(object sender, RoutedEventArgs e) => RefreshProcesses();

        private async void BtnNoticeAction_Click(object sender, RoutedEventArgs e)
        {
            if (_noticeAction == NoticeActionKind.InstallVbCable) await InstallVbCableEmbeddedAsync();
            else if (_noticeAction == NoticeActionKind.SwitchMicToCable)
            {
                TakeOverDefaultMicForCable(force: true);
            }
            else if (_noticeAction == NoticeActionKind.RestoreMicOnly)
            {
                if (RestoreDefaultMicIfTakenOver())
                {
                    RefreshDevices();
                    ShowToast("已临时切回原默认麦克风", string.Format("默认输入已切回「{0}」", GetDisplayOriginalMicName()), false);
                }
            }
            else if (_noticeAction == NoticeActionKind.RestoreDefaults)
            {
                var r = _renderDevices.FirstOrDefault(d => !d.IsVirtualCable);
                var c = (!string.IsNullOrEmpty(_originalDefaultMicId) ? _micDevices.FirstOrDefault(d => d.Id == _originalDefaultMicId && !d.IsVirtualCable) : null)
                        ?? _micDevices.FirstOrDefault(d => !d.IsVirtualCable);
                if (r != null) AudioEngineNative.SetDefaultDevice(r.Id);
                if (c != null) AudioEngineNative.SetDefaultDevice(c.Id);
                _weSwitchedDefaultMic = false;
                RefreshDevices();
            }
        }

        private async Task InstallVbCableEmbeddedAsync()
        {
            if (_isInstallingVbCable) return;
            _isInstallingVbCable = true;
            BtnNoticeAction.IsEnabled = false;
            var progress = new Progress<string>(msg => { TxtNoticeDesc.Text = msg; TxtFooterStatus.Text = msg; });
            try
            {
                bool ok = await VbCableHelper.InstallSilentlyAndPreserveDefaultsAsync(progress);
                RefreshDevices();
                if (ok) StartMixingCore(silent: true);
            }
            catch (Win32Exception wex) when (wex.NativeErrorCode == 1223)
            {
                TxtNoticeDesc.Text = "已取消管理员授权，点击右侧「自动安装」可随时重试";
                TxtFooterStatus.Text = "已取消 VB-Cable 驱动安装授权";
            }
            catch (Exception ex)
            {
                TxtNoticeDesc.Text = "安装失败：" + ex.Message;
            }
            finally
            {
                BtnNoticeAction.IsEnabled = true;
                _isInstallingVbCable = false;
            }
        }
    }
}
