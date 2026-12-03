using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Speech.Recognition;
using System.Speech.Synthesis;
using System.Windows.Forms;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        using (var mutex = new System.Threading.Mutex(true, "Local\\NexusVoiceAssistant", out bool first))
        {
            if (!first) return;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new DesktopIndicator());
        }
    }
}

internal sealed class DesktopIndicator : Form
{
    private readonly Label status = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter };
    private readonly NotifyIcon tray = new NotifyIcon { Icon = SystemIcons.Information, Text = "Nexus Voice", Visible = true };
    private readonly Timer listeningTimeout = new Timer { Interval = 12000 };
    private readonly Timer updateTimer = new Timer { Interval = 60000 };
    private SpeechRecognitionEngine recognizer;
    private SpeechSynthesizer voice;
    private Grammar wakeGrammar;
    private DictationGrammar conversation;
    private readonly Weather weather;
    private bool waitingForZip;
    private bool thinking;
    private bool listening;
    private bool speaking;
    private bool leaving;
    private bool paused;
    private DateTime lastInteraction = DateTime.UtcNow;
    private DateTime nextUpdateCheck = DateTime.UtcNow;
    private readonly string appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NexusVoiceData");

    internal DesktopIndicator()
    {
        weather = new Weather(appData);
        Text = "Nexus Voice";
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Size = new Size(240, 68);
        var area = Screen.PrimaryScreen.WorkingArea;
        Location = new Point(area.Right - Width - 24, area.Bottom - Height - 24);
        BackColor = Color.FromArgb(17, 27, 43);
        status.ForeColor = Color.FromArgb(126, 221, 255);
        status.Font = new Font("Segoe UI", 11, FontStyle.Bold);
        Controls.Add(status);
        var menu = new ContextMenuStrip();
        menu.Items.Add("Show desktop indicator", null, (s, e) => Show());
        menu.Items.Add("Hide desktop indicator", null, (s, e) => Hide());
        var microphone = new ToolStripMenuItem("Pause microphone");
        microphone.Click += (s, e) =>
        {
            if (recognizer == null) return;
            paused = !paused;
            microphone.Text = paused ? "Resume microphone" : "Pause microphone";
            if (paused) StandBy();
            else status.Text = "●  Say Hey Nexus";
        };
        menu.Items.Add(microphone);
        menu.Items.Add("Exit Nexus", null, (s, e) => ExitAssistant());
        tray.ContextMenuStrip = menu;
        status.ContextMenuStrip = menu;
        tray.DoubleClick += (s, e) => Show();
        listeningTimeout.Tick += (s, e) => StandBy();
        updateTimer.Tick += async (s, e) =>
        {
            if (DateTime.UtcNow < nextUpdateCheck || !IsIdle()) return;
            nextUpdateCheck = DateTime.UtcNow.AddHours(4);
            try
            {
                if (await Updates.TryInstallAsync(appData, IsIdle)) ExitAssistant();
            }
            catch (Exception error)
            {
                Trace.WriteLine(error);
            }
        };
        Shown += (s, e) => StartVoice();
    }

    protected override bool ShowWithoutActivation => true;

    private void StartVoice()
    {
        updateTimer.Start();
        try
        {
            recognizer = new SpeechRecognitionEngine(new System.Globalization.CultureInfo("en-US"));
            voice = new SpeechSynthesizer();
            var phrase = new GrammarBuilder("Hey Nexus") { Culture = recognizer.RecognizerInfo.Culture };
            wakeGrammar = new Grammar(phrase);
            conversation = new DictationGrammar { Enabled = false };
            recognizer.LoadGrammar(wakeGrammar);
            recognizer.LoadGrammar(conversation);
            recognizer.SetInputToDefaultAudioDevice();
            recognizer.SpeechRecognized += (s, e) =>
            {
                var result = e.Result;
                if (!leaving && IsHandleCreated) BeginInvoke(new Action(() => Recognized(result)));
            };
            voice.SpeakCompleted += (s, e) =>
            {
                if (leaving || !IsHandleCreated) return;
                BeginInvoke(new Action(() =>
                {
                    speaking = false;
                    lastInteraction = DateTime.UtcNow;
                    if (listening && !paused) StartListening();
                    else StandBy();
                }));
            };
            recognizer.RecognizeAsync(RecognizeMode.Multiple);
            StandBy();
        }
        catch (Exception error)
        {
            status.Text = "Microphone or speech unavailable";
            Trace.WriteLine(error);
        }
    }

    private async void Recognized(RecognitionResult result)
    {
        if (leaving || paused || speaking || thinking || result.Confidence < 0.55) return;
        if (result.Grammar == wakeGrammar && !listening)
        {
            listening = true;
            Say("I'm listening.");
            return;
        }

        if (!listening || result.Grammar != conversation) return;
        var command = result.Text.ToLowerInvariant().Trim(' ', '.', '?', '!');
        if (command == "stop listening" || command == "go to sleep")
        {
            StandBy();
            return;
        }

        if (waitingForZip)
        {
            string zip = Weather.ReadZip(command);
            if (zip == null)
            {
                Say("Please say the five digits of your ZIP code, one at a time.");
                return;
            }
            waitingForZip = false;
            await SpeakTemperatureAsync(zip, "");
            return;
        }

        var words = command.Split(' ');
        var now = DateTime.Now;
        var answer = "";
        if (words.Contains("time")) answer = "It's " + now.ToString("h:mm tt") + ". ";
        if (words.Contains("date") || words.Contains("day") || words.Contains("today"))
            answer += "Today is " + now.ToString("dddd, MMMM d, yyyy") + ".";
        if (words.Any(word => word == "temperature" || word == "weather" || word == "outside"))
        {
            await SpeakTemperatureAsync(null, answer.Trim());
            return;
        }
        Say(answer.Length == 0 ? "You can ask me for the time, date, or outdoor temperature." : answer.Trim());
    }

    private async System.Threading.Tasks.Task SpeakTemperatureAsync(string zip, string prefix)
    {
        listeningTimeout.Stop();
        thinking = true;
        conversation.Enabled = false;
        status.Text = "◉  Checking weather";
        var result = await weather.GetTemperatureAsync(zip);
        thinking = false;
        if (leaving || paused || !listening) return;
        waitingForZip = result == null;
        var reply = result ?? "For the outdoor temperature, say the five digits of your ZIP code.";
        Say((prefix + " " + reply).Trim());
    }

    private void Say(string text)
    {
        listeningTimeout.Stop();
        speaking = true;
        lastInteraction = DateTime.UtcNow;
        status.Text = "◉  Speaking";
        wakeGrammar.Enabled = false;
        conversation.Enabled = false;
        voice.SpeakAsync(text);
    }

    private void StartListening()
    {
        status.Text = "◉  Listening";
        wakeGrammar.Enabled = false;
        conversation.Enabled = true;
        listeningTimeout.Stop();
        listeningTimeout.Start();
    }

    private void StandBy()
    {
        listeningTimeout.Stop();
        listening = false;
        waitingForZip = false;
        status.Text = paused ? "○  Microphone paused" : "●  Say Hey Nexus";
        if (wakeGrammar != null) wakeGrammar.Enabled = !paused;
        if (conversation != null) conversation.Enabled = false;
    }

    private bool IsIdle() => !leaving && !listening && !speaking && !thinking &&
        DateTime.UtcNow - lastInteraction > TimeSpan.FromSeconds(20);

    private void ExitAssistant()
    {
        leaving = true;
        Close();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!leaving && e.CloseReason == CloseReason.UserClosing)
        {
            Hide();
            e.Cancel = true;
            return;
        }

        leaving = true;
        listeningTimeout.Dispose();
        updateTimer.Dispose();
        tray.Dispose();
        recognizer?.Dispose();
        voice?.Dispose();
        base.OnFormClosing(e);
    }
}
