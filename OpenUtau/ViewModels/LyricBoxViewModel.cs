// ============================================================================
// Date         : 06/11/2026 (B.E. 2569 / A.D. 2026)
// File Name    : LyricBoxViewModel.cs
// Version      : 1.1
// Author Credit: Made And Checked By DELTA SYNTH & All Code Agentic AI Engine [ Original by OpenUtau Authors ]
// File Location: OpenUtau/ViewModels/LyricBoxViewModel.cs
// Description  : กรองคำแนะนำการเลือกหน่วยเสียง (Suggestions) ให้แสดงเฉพาะหน่วยเสียงที่คลังเสียงรองรับจริง (SupportsPhoneme)
// ============================================================================
using System;
using System.Linq;
using System.Threading.Tasks;
using DynamicData.Binding;
using OpenUtau.Core;
using OpenUtau.Core.Ustx;
using ReactiveUI;
using ReactiveUI.SourceGenerators;

namespace OpenUtau.App.ViewModels {
    partial class LyricBoxViewModel : ViewModelBase {
        public partial class SuggestionItem {
            public string Alias { get; set; } = string.Empty;
            public string Source { get; set; } = string.Empty;
        }

        [Reactive] public partial UVoicePart? Part { get; set; }
        [Reactive] public partial LyricBoxNoteOrPhoneme? NoteOrPhoneme { get; set; }
        [Reactive] public partial bool IsVisible { get; set; }
        [Reactive] public partial string? Text { get; set; }
        /// <summary>When editing phoneme: true = editing only tag; commit builds full = Text + "/" + PhonemeOtherPart.</summary>
        [Reactive] public partial bool EditPhonemeTagOnly { get; set; }
        /// <summary>When editing phoneme: true = editing only phoneme part; commit builds full = (PhonemeOtherPart + "/") + Text.</summary>
        [Reactive] public partial bool EditPhonemePhonemeOnly { get; set; }
        /// <summary>The other part (phoneme-only when EditPhonemeTagOnly, tag when EditPhonemePhonemeOnly).</summary>
        [Reactive] public partial string? PhonemeOtherPart { get; set; }
        [Reactive] public partial SuggestionItem? SelectedSuggestion { get; set; }
        [Reactive] public partial ObservableCollectionExtended<SuggestionItem> Suggestions { get; set; }

        public bool IsAliasBox => isAliasBox.Value;
        private readonly ObservableAsPropertyHelper<bool> isAliasBox;

        public LyricBoxViewModel() {
            Text = string.Empty;
            Suggestions = new ObservableCollectionExtended<SuggestionItem>();

            this.WhenAnyValue(x => x.Text, x => x.IsVisible)
                .Subscribe(_ => UpdateSuggestion());
            ObservableMixins.WhereNotNull(this.WhenAnyValue(x => x.SelectedSuggestion))
                .Subscribe(ss => Serilog.Log.Information(ss.Alias));

            isAliasBox = this.WhenAnyValue(x => x.NoteOrPhoneme)
                .Select(v => v is LyricBoxPhoneme)
                .ToProperty(this, x => x.IsAliasBox);
        }

        private void UpdateSuggestion() {
            if (Part == null || NoteOrPhoneme == null) {
                Suggestions.Clear();
                return;
            }
            var singer = DocManager.Inst.Project.tracks[Part.trackNo].Singer;
            if (singer == null || !singer.Found || !singer.Loaded) {
                Suggestions.Clear();
                Suggestions.Add(new SuggestionItem() {
                    Alias = "No Singer",
                });
                return;
            }
            var scheduler = TaskScheduler.FromCurrentSynchronizationContext();
            Task.Run(() => singer.GetSuggestions(Text ?? "", IsAliasBox).Select(oto => new SuggestionItem() {
                Alias = oto.Key,
                Source = string.IsNullOrEmpty(oto.Value.Set)
                    ? singer.Id
                    : oto.Key == oto.Value.Alias
                        ? $"{oto.Value.Set}"
                        : ThemeManager.GetString("oto.phonetic"),
            }).Take(32).ToList()).ContinueWith(task => {
                Suggestions.Clear();
                if (!string.IsNullOrEmpty(Text) && Core.Util.ActiveLyricsHelper.Inst.Current != null) {
                    string text = Core.Util.ActiveLyricsHelper.Inst.Current.Convert(Text);
                    if (Core.Util.Preferences.Default.LyricsHelperBrackets) {
                        text = $"[{text}]";
                    }
                    // กรองหน่วยเสียงให้แสดงเฉพาะส่วนที่คลังเสียงรองรับจริงเท่านั้น
                    bool supported = true;
                    if (IsAliasBox) {
                        string clean = text.Trim('[', ']');
                        supported = singer.SupportsPhoneme(clean);
                    }
                    if (supported) {
                        Suggestions.Add(new SuggestionItem() {
                            Alias = text,
                            Source = Core.Util.ActiveLyricsHelper.Inst.Current.Source,
                        });
                    }
                }
                if (!task.IsFaulted) {
                    Suggestions.AddRange(task.Result);
                }
            }, scheduler);
        }

        public void Commit() {
            if (Part == null || NoteOrPhoneme == null || Text == null) {
                return;
            }
            if (!IsAliasBox) {
                var note = NoteOrPhoneme as LyricBoxNote;
                if (Text == note!.Unwrap().lyric) {
                    return;
                }
            } else {
                var phoneme = NoteOrPhoneme as LyricBoxPhoneme;
                var currentPhoneme = phoneme!.Unwrap().phoneme;
                string textToApply = Text!;
                if (EditPhonemeTagOnly && !string.IsNullOrEmpty(PhonemeOtherPart)) {
                    textToApply = Text + "/" + PhonemeOtherPart;
                } else if (EditPhonemePhonemeOnly) {
                    textToApply = string.IsNullOrEmpty(PhonemeOtherPart) ? Text : (PhonemeOtherPart + "/" + Text);
                }
                if (textToApply == currentPhoneme) {
                    return;
                }
                Text = textToApply;
            }
            if (IsAliasBox) {
                DocManager.Inst.StartUndoGroup("command.phoneme.edit");
                var phoneme = (NoteOrPhoneme as LyricBoxPhoneme)!.Unwrap();
                var note = phoneme.Parent;
                int index = phoneme.index;
                DocManager.Inst.ExecuteCmd(new ChangePhonemeAliasCommand(Part, note.Extends ?? note, index, Text!));
            } else {
                DocManager.Inst.StartUndoGroup("command.note.lyric");
                DocManager.Inst.ExecuteCmd(new ChangeNoteLyricCommand(Part, (NoteOrPhoneme as LyricBoxNote)!.Unwrap(), Text));
            }
            DocManager.Inst.EndUndoGroup();
        }
    }

    public abstract class LyricBoxNoteOrPhoneme { }
    public partial class LyricBoxNote : LyricBoxNoteOrPhoneme {
        public UNote note;
        public LyricBoxNote(UNote note) { this.note = note; }
        public UNote Unwrap() => note;
    }
    public partial class LyricBoxPhoneme : LyricBoxNoteOrPhoneme {
        public UPhoneme phoneme;
        public LyricBoxPhoneme(UPhoneme phoneme) { this.phoneme = phoneme; }
        public UPhoneme Unwrap() => phoneme;
    }
}
