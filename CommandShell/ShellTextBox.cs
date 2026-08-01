// Copyright (C) Microsoft Corporation. All rights reserved.

using System;
using System.Collections;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Drawing;
using System.Data;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Text;
using System.IO;
using System.Text.RegularExpressions;
using EnvDTE;
using System.Collections.Generic;

namespace Microsoft.VSPowerToys.VSCmdShell
{
	/// <summary>
	/// ShellTextBox is an implementation of RichTextBox that behaves similar to a command shell window.
    /// Its primary purpose is to host one of IShellHost implementations and allow user to intearc with the hosted shell.
   	/// </summary>
    [GuidAttribute("D1DE0220-67BE-48c4-8D88-19780F710A00")]
    [System.Runtime.InteropServices.ComVisible(true)]
    public sealed class ShellTextBox : RichTextBox, IShellUI
	{
		#region Global variables
		
        private delegate void UpdateTextHandler(string text);

        private _DTE extensibilityObject;
		
        private StringCollection matchDirectoryForStrings;

        private StringBuilder buffer = new StringBuilder(1024);

        /// <summary>
        /// Output waiting to be appended on the UI thread (see AddText).
        /// </summary>
        private StringBuilder pendingOutput = new StringBuilder(8192);

        private bool flushScheduled;

        /// <summary>
        /// Index where the line currently being written starts. Needed to rewrite a line
        /// in place when a carriage return arrives, and to work out tab stops.
        /// </summary>
        private int lineStartIndex;

        /// <summary>
        /// Upper bound on retained text; older lines are dropped past this.
        /// </summary>
        private const int MaximumScrollback = 1000000;

        /// <summary>
        /// Upper bound on the remembered last output line (see UpdateLastLine). Only the
        /// prompt is ever read out of it, so a kilobyte is generous.
        /// </summary>
        private const int MaximumLastLine = 1024;

        /// <summary>
        /// Console tab stops are every 8 columns; RichEdit's own are unrelated to the
        /// font, so tabs are expanded on the way in.
        /// </summary>
        private const int TabWidth = 8;

        /// <summary>
        /// Reference to Visual Studio extensibility object.
        /// </summary>
		public _DTE ExtensibilityObject
		{
			get
			{
				return extensibilityObject;
			}

			set
			{
				extensibilityObject = value;
                this.ApplyChangesFontsAndColors();
			}
		}

        /// <summary>
        /// Command browser to list possible entries for Visual Studio commands
        /// </summary>
		private Browser commandBrowser; 
		
       
        /// <summary>
        /// A collection of previously issued commands.
        /// </summary>
        private CommandHistoryCollection history     = new CommandHistoryCollection();
		
        /// <summary>
        /// A collection of possible auto complete entries.
        /// </summary>
        private AutoCompleteCollection autoList;
		
        /// <summary>
        /// Index where the current command line starts. User is not allowed to type before this index.
        /// </summary>
        private int CurrentCommandStartIndex;

        
        /// <summary>
        /// A copy of the last appended line, in case of some shells this can
        /// be used to parse current directory;
        /// </summary>
        private string LastAppendedLine;

        /// <summary>
        /// This is the index where command browsers was shown for the last time.
        /// Only the text after this index will be replaced.
        /// </summary>
        private int CommandBrowserStartIndex;

        /// <summary>
        /// Interface to interact with hosted shell.
        /// </summary>
        private IShellHost shellHost;

        /// <summary>
        /// If set to true, it means user is currently going through auto complete list by repeated presseing Tab or Shift + Tab
        /// </summary>
        private bool inAutoCompleteCycle;

        /// <summary>
        /// True while the user is walking the history with Up/Down, during which the
        /// prefix filter set from the partially typed command stays in effect.
        /// </summary>
        private bool inHistoryCycle;

        /// <summary>
        /// Sync object used to lock textbox data entry
        /// </summary>
        private object syncObject = new Object();

        /// <summary>
        /// Reset event to notify a thread that a line is read from the user.
        /// </summary>
        private System.Threading.ManualResetEvent lineCompleted = new System.Threading.ManualResetEvent(false);

        /// <summary>
        /// Buffer holding lines read from user to be used in ReadLine implementation.
        /// </summary>
        /// <remarks>Collection is not guareented to be thread safe</remarks>
        private Collection<string> readLineBuffer = new Collection<string>();

        /// <summary>
        /// This must be set to true when read line method is called so that we don't issue the line user entered as a command
        /// or we try to do auto complete in the mean time.
        /// </summary>
        private bool inReadLine;

        /// <summary>
        /// This variable is set to true if an application is running on the shell right now.
        /// If it is true all user input is buffered and 
        /// </summary>
        private bool isApplicationRunning;

         #endregion 

        #region Private Properties

        /// <summary>
        /// Gets the text for the current command user is typing.
        /// </summary>
        private string CurrentCommandText
        {
            get
            {
                return this.Text.Substring(this.CurrentCommandStartIndex);
            }
        }

        /// <summary>
        /// Gets the current command line including the prefix as well. 
        /// </summary>
        private string CurrentCommandLine
        {
            get
            {
                return this.LastAppendedLine;
            }
        }

        #endregion 

        #region Constructors

        public ShellTextBox()
        {
            // This call is required by the Windows.Forms Form Designer.
            InitializeComponent();
            this.SetupContextMenu();
            commandBrowser = new Browser();
            commandBrowser.UserSelected += new EventHandler(CommandBrowserOnUserSelect);
            matchDirectoryForStrings = new StringCollection();
            String[] myArr = new String[] { "cd"};
            matchDirectoryForStrings.AddRange(myArr);
            this.LoadHistory();
            this.ApplyChangesFontsAndColors();
        }

        #endregion

        #region Methods - initialization /cleanup

        /// <summary> 
		/// Clean up any resources being used.
		/// </summary>
		protected override void Dispose( bool disposing )
		{
			if( disposing )
			{
                this.SaveHistory();
                // Settings.Default outlives every panel, so a control that stays
                // subscribed is never collected - and the next settings save would call
                // back into a disposed control.
                try { Properties.Settings.Default.SettingsSaving -= this.Default_SettingsSaving; }
                catch (Exception) { }
                if (this.commandBrowser != null)
                {
                    this.commandBrowser.Dispose();
                }
				if (this.shellHost != null)
                {
                    this.shellHost.Dispose();
                }
			}
			base.Dispose( disposing );
		}
		
		

		/// <summary> 
		/// Required method for Designer support - do not modify 
		/// the contents of this method with the code editor.
		/// </summary>
		private void InitializeComponent()
		{
			this.Dock = System.Windows.Forms.DockStyle.Fill;
            this.AcceptsTab = true;
            this.Location = new System.Drawing.Point(0, 0);
            this.Multiline = true;
            this.Name = "cmdTextBox1";
            this.Size = new System.Drawing.Size(538, 350);
            this.TabIndex = 0;
            this.ReadOnly = true;
            
            // Register for events
            this.MouseDoubleClick += new MouseEventHandler(HandleMouseDoubleClick);
            this.KeyDown += new KeyEventHandler(HandleKeyDown);
            this.KeyPress += new KeyPressEventHandler(this.HandleKeyPressEvent);
            this.KeyUp += new KeyEventHandler(HandleKeyUp);
            Properties.Settings.Default.SettingsSaving += new System.Configuration.SettingsSavingEventHandler(Default_SettingsSaving);
        }

        /// <summary>
        /// Setups the context menu for the tool window. Context menu contains commands to cut/copy/paste text and open options dialog.
        /// </summary>
        private void SetupContextMenu()
        {
            // Create the context menu
            // Copy deliberately carries no Shortcut: WinForms dispatches menu shortcuts
            // from ProcessCmdKey, which runs *before* KeyDown, so registering Ctrl+C here
            // would swallow the key and the KeyDown handler could never tell "copy the
            // selection" apart from "interrupt the running command". The accelerator text
            // after the tab keeps the hint visible; the key itself is handled in
            // CtrlKeyDownHandling.
            ContextMenu menu = new ContextMenu(new MenuItem[] {
                new MenuItem(Strings.ContextMenu_Cut, new EventHandler(this.CutText), Shortcut.CtrlX),
                new MenuItem(Strings.ContextMenu_Copy + "\tCtrl+C", new EventHandler(this.CopyText)),
                new MenuItem(Strings.ContextMenu_Paste, new EventHandler(this.PasteText), Shortcut.CtrlV),
                new MenuItem(Strings.ContextMenu_Delete, new EventHandler(this.DeleteSelection), Shortcut.Del),
                new MenuItem(Strings.ContextMenu_Options, new EventHandler(
                    delegate(object o, EventArgs e){
                         extensibilityObject.ExecuteCommand("Tools.Options", String.Empty);
                    })),
                new MenuItem(Strings.ContextMenu_Seperator), // Used as seperator
                new MenuItem("Stop Running Command\tCtrl+Break", new EventHandler(this.StopRunningCommand)),
                new MenuItem(Strings.ContextMenu_Restart, new EventHandler(this.RestartShell))});
            menu.Popup += new EventHandler(CheckContextMenuEntries);
            menu.Collapse += new EventHandler(delegate(object o, EventArgs e)
            {
                this.contextMenuVisible = false;
                this.Cursor = Cursors.IBeam;
            });
            this.ContextMenu = menu;
        }

        #region Jumping to a diagnostic

        // Compiler and linter output is the main reason to keep a console inside the IDE,
        // so make it navigable: double-clicking a diagnostic opens the file at that line.
        // Covers the MSVC form "path(12): error C2065" (with an optional column) and the
        // gcc/clang form "path:12:5: error:".
        private static readonly Regex DiagnosticPattern = new Regex(
            @"^\s*(?<file>(?:[A-Za-z]:)?[^:*?""<>|]+?)(?:\((?<line>\d+)(?:,\d+)?\)|:(?<line2>\d+)(?::\d+)?)\s*:",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private void HandleMouseDoubleClick(object sender, MouseEventArgs e)
        {
            try
            {
                string line = this.GetLineAt(this.GetCharIndexFromPosition(e.Location));
                if (line == null) { return; }

                Match match = DiagnosticPattern.Match(line);
                if (!match.Success) { return; }

                string file = match.Groups["file"].Value.Trim();
                string number = match.Groups["line"].Success
                    ? match.Groups["line"].Value
                    : match.Groups["line2"].Value;
                if (file.Length == 0 || number.Length == 0) { return; }

                if (!Path.IsPathRooted(file))
                {
                    string workingDirectory = this.shellHost.GetCurrentWorkingDirectory(this.CurrentCommandLine);
                    if (workingDirectory == null) { return; }
                    file = Path.Combine(workingDirectory, file);
                }
                if (!File.Exists(file)) { return; }

                this.OpenInEditor(file, int.Parse(number, System.Globalization.CultureInfo.InvariantCulture));
            }
            catch (Exception)
            {
                // Never let a stray click take Visual Studio down.
            }
        }

        /// <summary>
        /// Returns the whole logical line containing the given character index. Not
        /// GetLineFromCharIndex plus Lines[], which disagree once word wrap kicks in.
        /// </summary>
        private string GetLineAt(int index)
        {
            string text = this.Text;
            if (text.Length == 0) { return null; }
            if (index < 0) { index = 0; }
            if (index > text.Length - 1) { index = text.Length - 1; }

            int start = text.LastIndexOf('\n', index);
            start = (start < 0) ? 0 : start + 1;
            int end = text.IndexOf('\n', start);
            if (end < 0) { end = text.Length; }
            return text.Substring(start, end - start);
        }

        private void OpenInEditor(string file, int lineNumber)
        {
            if (this.extensibilityObject == null) { return; }
            this.extensibilityObject.ItemOperations.OpenFile(file, EnvDTE.Constants.vsViewKindTextView);
            EnvDTE.Document document = this.extensibilityObject.ActiveDocument;
            if (document == null) { return; }
            EnvDTE.TextSelection selection = document.Selection as EnvDTE.TextSelection;
            if (selection != null)
            {
                selection.GotoLine(lineNumber, false);
            }
        }

        #endregion

        private const int WM_SETCURSOR = 0x0020;

        [DllImport("user32.dll")]
        private static extern IntPtr SetCursor(IntPtr handle);

        /// <summary>
        /// True while the context menu is on screen; see WndProc.
        /// </summary>
        private bool contextMenuVisible;

        /// <summary>
        /// Keeps the arrow cursor while the context menu is open. The native RichEdit
        /// window answers WM_SETCURSOR by re-selecting the text caret, which silently
        /// undoes both Control.Cursor and Cursor.Current, so the caret stayed on screen
        /// over the menu. Handling the message here - and reporting it as handled - is
        /// what actually makes the arrow stick.
        /// </summary>
        protected override void WndProc(ref Message m)
        {
            if (this.contextMenuVisible && m.Msg == WM_SETCURSOR)
            {
                SetCursor(Cursors.Default.Handle);
                m.Result = (IntPtr)1;
                return;
            }
            base.WndProc(ref m);
        }

        /// <summary>
        /// Restarts the shell environment
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void RestartShell(object sender, EventArgs e)
        {
            if (!this.InvokeRequired)
            {
                lock (this.syncObject)
                {
                    if (this.shellHost != null)
                    {
                        this.shellHost.Dispose();
                        this.shellHost = null;
                    }
                    this.Clear();
                    this.ResetAnsiState();
                    // History deliberately survives a restart - it is the user's, not the
                    // shell process's.
                    this.history.ResetList();
                    this.StartShell();
                }
            }
            else
            {
                this.BeginInvoke(new EventHandler(this.RestartShell), sender, e);
            }
        }

        /// <summary>
        /// Determines the starting directory by looking at user's preferences
        /// </summary>
        /// <returns>A valid directory or empty/null information</returns>
        private string DetermineStartingDirectory()
        {
            foreach (StartingDirectoryPreference choice in StartingDirectorySetting.UserSettings.Preferences)
            {
                if (choice == StartingDirectoryPreference.ShellDefault) break;
                string directory = DetermineStartingDirectory(choice);
                if (!String.IsNullOrEmpty(directory)) {
                    return directory;
                }
            }
            return null;
        }

        /// <summary>
        /// Determines the starting directory for the provided preference
        /// </summary>
        /// <param name="preference">Preference to look up</param>
        /// <returns>A valid directory or empty/null information</returns>
        private string DetermineStartingDirectory(StartingDirectoryPreference preference)
        {
            switch (preference)
            {
                case StartingDirectoryPreference.Custom:
                    if (!String.IsNullOrEmpty(StartingDirectorySetting.UserSettings.CustomDirectory) &&
                        Directory.Exists(StartingDirectorySetting.UserSettings.CustomDirectory))
                    {
                        return StartingDirectorySetting.UserSettings.CustomDirectory;
                    }
                    break;
                case StartingDirectoryPreference.ProjectDirectory:
                    /// Try to get current project directory if there is one
                    object[] activeProjects = (object[])(this.ExtensibilityObject.ActiveSolutionProjects);
                    if (activeProjects.Length > 0)
                    {
                        Project activeProject = activeProjects[0] as Project;
                        if (activeProject != null)
                        {
                            try
                            {
                                return Path.GetDirectoryName(activeProject.FileName);
                            }
                            catch (ArgumentException)
                            {
                                return null;
                            }
                            catch (PathTooLongException)
                            {
                                return null;
                            }
                        }
                    }
                    break;
                case StartingDirectoryPreference.SolutionDirectory:
                    Solution currentSolution = this.ExtensibilityObject.Solution;
                    if (currentSolution != null && 
                        !String.IsNullOrEmpty(currentSolution.FileName))
                    {
                        try
                        {
                            return Path.GetDirectoryName(currentSolution.FileName);
                        }
                        catch (ArgumentException)
                        {
                            return null;
                        }
                        catch (PathTooLongException)
                        {
                            return null;
                        }
                    }
                    break;
                default:
                    break;
            }
            return null;
        }

        /// <summary>
        /// Starts the shell process
        /// </summary>
        /// <returns>True if successfull, false otherwise </returns>
        public bool StartShell()
        {
            try
            {
                this.shellHost = ShellLoader.LoadSelectedShell();
                string startingDirectory = DetermineStartingDirectory();
                this.shellHost.InitializeShellProcess(this, startingDirectory);
                return true;
            }
            catch (ShellLoadException ex)
            {
                MessageBox.Show(
                        String.Format(
                            System.Globalization.CultureInfo.CurrentCulture,
                            Strings.ShellLoadError_SelectedShellError,
                            ex.Message),
                        Strings.ShellLoadError_UserMessageCaption,
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error,
                        MessageBoxDefaultButton.Button1,
                        MessageBoxOptions.DefaultDesktopOnly);
                return false;
            }
        }

        /// <summary>
        /// Checks context menu entries and enables/disabled them depending on the cursor position, selection and clipboard contents.
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        void CheckContextMenuEntries(object sender, EventArgs e)
        {
            this.Cursor = Cursors.Default;
            // Assigning Cursor is not enough on its own - the native RichEdit re-asserts
            // the text caret on every WM_SETCURSOR - so also let WndProc answer that
            // message for as long as the menu is up.
            this.contextMenuVisible = true;
            this.ContextMenu.MenuItems[0].Enabled = (this.SelectionStart >= this.CurrentCommandStartIndex) &&
                this.SelectionLength > 0;
            this.ContextMenu.MenuItems[1].Enabled = this.SelectionLength > 0;
            this.ContextMenu.MenuItems[2].Enabled = (this.SelectionStart >= this.CurrentCommandStartIndex) &&
                Clipboard.ContainsText();
            this.ContextMenu.MenuItems[3].Enabled = (this.SelectionStart >= this.CurrentCommandStartIndex) &&
                this.SelectionLength > 0;
            
        }

        void Default_SettingsSaving(object sender, CancelEventArgs e)
        {
            this.ApplyChangesFontsAndColors();
        }

        /// <summary>
        /// Applies font settings and colors from the settings file to current window.
        /// </summary>
        private void ApplyChangesFontsAndColors()
		{
            if (this.InvokeRequired)
            {
                this.Invoke(new MethodInvoker(this.ApplyChangesFontsAndColors));
                return;
            }
			bool oldAutoSize = AutoSize;
			AutoSize = true;

			System.Drawing.Font newFont = System.Windows.Forms.Control.DefaultFont;

            if (Properties.Settings.Default.ConsoleFontUseVS && ExtensibilityObject != null)
            {
                    newFont = Utils.CodeWindowFont;
                    this.BackColor = Utils.CodeWindowBackColor;
                    this.ForeColor = Utils.CodeWindowForeColor;
            }
            else
            {
                newFont = Properties.Settings.Default.ConsoleFont;
                this.ForeColor = Properties.Settings.Default.ConsoleFontColor;
                this.BackColor = Properties.Settings.Default.ConsoleFontBackColor;
            }
            Font = newFont;
            AutoSize = oldAutoSize;
		}

		
		
		#endregion

        #region Methods - Modifying text displayed

        /// <summary>
        /// Copies text from the window
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void CopyText(object sender, EventArgs e)
        {
            this.Copy();
        }

        /// <summary>
        /// Pastes text from clipboard only if cursor is at a point wher user can type.
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void PasteText(object sender, EventArgs e)
        {
            if (this.SelectionStart >= this.CurrentCommandStartIndex)
            {
                if (Clipboard.ContainsText())
                {
                    string textToPaste = Clipboard.GetText().Replace("\r\n", "\n").Replace('\r', '\n');
                    if (textToPaste.IndexOf('\n') < 0)
                    {
                        this.SelectedText = textToPaste;
                        return;
                    }

                    // Pasting several lines runs them one by one, the way a terminal
                    // would. They used to be inserted as a single blob that cmd then
                    // executed all at once, with no prompts in between and the whole
                    // thing recorded as one history entry. A trailing fragment with no
                    // newline is left on the command line to be finished by hand.
                    string[] lines = textToPaste.Split('\n');
                    for (int i = 0; i < lines.Length - 1; i++)
                    {
                        this.SelectedText = lines[i];
                        this.IssueCommand();
                    }
                    this.SelectedText = lines[lines.Length - 1];
                }

            }
        }

        /// <summary>
        /// Deletes the selected text if it is modifiable by user
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void DeleteSelection(object sender, EventArgs e)
        {
            if (this.SelectionStart >= this.CurrentCommandStartIndex)
            {
                /// We need to set read only to false otherwise selected text can not be changed
                /// to empty text
                this.ReadOnly = false;
                this.SelectedText = String.Empty;
                this.ReadOnly = true;
                UpdateCommandBrowser();
            }
        }

        /// <summary>
        /// Cuts the text and copies it to clipboard only if text is modifiable by user
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void CutText(object sender, EventArgs e)
        {
            if (this.SelectionStart >= this.CurrentCommandStartIndex && this.SelectionLength > 0)
            {
                string cutText = this.SelectedText;
                Clipboard.SetText(cutText);
                this.DeleteSelection(sender,e);
            }
        }

        /// <summary>
        /// Adds text to end of the text box, also updates the beginning
        /// of current command line.
        /// </summary>
        /// <param name="text"></param>
        /// <remarks>
        /// Output is queued and drained on the UI thread, rather than marshalled per
        /// chunk: a burst then costs one append instead of one per read, and the reader
        /// thread never blocks waiting for a repaint. It also removes the old deadlock
        /// risk, where the reader held the host's lock inside a synchronous Invoke while
        /// the UI thread was waiting for that same lock.
        /// </remarks>
        private void AddText(string text)
        {
            if (String.IsNullOrEmpty(text)) { return; }

            bool schedule = false;
            lock (this.pendingOutput)
            {
                this.pendingOutput.Append(text);
                if (!this.flushScheduled)
                {
                    this.flushScheduled = true;
                    schedule = true;
                }
            }

            if (!this.InvokeRequired)
            {
                // Already on the UI thread - drain now so text the caller appends around
                // a command keeps its order.
                this.DrainPendingOutput();
                return;
            }

            if (schedule)
            {
                try
                {
                    this.BeginInvoke(new MethodInvoker(this.DrainPendingOutput));
                }
                catch (InvalidOperationException)
                {
                    // The window is gone; drop the text rather than take the IDE down.
                    lock (this.pendingOutput) { this.flushScheduled = false; }
                }
            }
        }

        private void DrainPendingOutput()
        {
            string text;
            lock (this.pendingOutput)
            {
                this.flushScheduled = false;
                if (this.pendingOutput.Length == 0) { return; }
                text = this.pendingOutput.ToString();
                this.pendingOutput.Length = 0;
            }

            if (this.IsDisposed || !this.IsHandleCreated) { return; }

            if (this.ClientSize.Width <= 0 || this.ClientSize.Height <= 0)
            {
                // The control hasn't been drawn for the first time yet,
                // buffer the text until after it has been.
                buffer.Append(text);
                return;
            }

            // Keep whatever the user is selecting: output arriving a chunk at a time used
            // to reset the selection constantly, so during a long-running command it was
            // impossible to select and copy anything.
            int selectionStart = this.SelectionStart;
            int selectionLength = this.SelectionLength;
            bool restoreSelection = selectionLength > 0 &&
                (selectionStart + selectionLength) <= this.TextLength;

            string plain = this.AppendAnsiText(text);
            UpdateLastLine(plain);

            int removed = this.TrimScrollback();
            if (restoreSelection)
            {
                selectionStart -= removed;
                if (selectionStart >= 0)
                {
                    this.Select(selectionStart, selectionLength);
                }
            }
        }

        /// <summary>
        /// Caps the scrollback. Nothing ever removed text before, so a "tree C:\" or a
        /// verbose build grew the control without bound and slowed the whole IDE down,
        /// because every coloured run re-selects into an ever larger document.
        /// </summary>
        /// <returns>How many characters were removed from the top.</returns>
        private int TrimScrollback()
        {
            if (this.TextLength <= MaximumScrollback) { return 0; }

            int cut = this.TextLength - (MaximumScrollback * 3 / 4);
            // Trim whole lines, so the remaining text still starts at a line boundary.
            int lineEnd = this.Text.IndexOf('\n', cut);
            cut = (lineEnd < 0) ? this.TextLength : lineEnd + 1;

            this.ReadOnly = false;
            this.Select(0, cut);
            this.SelectedText = String.Empty;
            this.ReadOnly = true;
            this.Select(this.TextLength, 0);

            this.CurrentCommandStartIndex = Math.Max(0, this.CurrentCommandStartIndex - cut);
            this.CommandBrowserStartIndex = Math.Max(0, this.CommandBrowserStartIndex - cut);
            this.lineStartIndex = Math.Max(0, this.lineStartIndex - cut);
            return cut;
        }

        /// <summary>
        /// Remembers the last line of output, which is what Tab completion parses the
        /// working directory out of (see CommandShellHost.GetCurrentWorkingDirectory).
        /// </summary>
        /// <remarks>
        /// The argument comes from AppendAnsiText, which deliberately normalises line
        /// endings to a bare '\n': a carriage return is state there, not text, because a
        /// lone CR means "redraw this line" for progress bars. So the separator to look
        /// for is '\n' - testing for Environment.NewLine ("\r\n") never matched, the
        /// whole chunk was kept as the "last line", the prompt never parsed, and Tab
        /// silently completed nothing.
        /// </remarks>
        private void UpdateLastLine(string text)
        {
            int lineBreak = text.LastIndexOf('\n');
            if (lineBreak >= 0)
            {
                this.LastAppendedLine = text.Substring(lineBreak + 1);
            }
            else
            {
                // No line break in this chunk, so it continues the line the previous one
                // left open. Replacing here would keep only the tail: cmd.exe can split a
                // prompt across two reads ("D:\wo" then "rk>"), and a chunk holding only a
                // colour escape produces no plain text at all - both used to wipe the
                // remembered prompt and leave Tab with no directory to complete against.
                string carried = (this.LastAppendedLine == null) ? String.Empty : this.LastAppendedLine;
                this.LastAppendedLine = carried + text;
            }

            // A program that redraws with bare carriage returns and never emits a newline
            // would otherwise grow this without bound.
            if (this.LastAppendedLine.Length > MaximumLastLine)
            {
                this.LastAppendedLine = this.LastAppendedLine.Substring(
                    this.LastAppendedLine.Length - MaximumLastLine);
            }

            this.CurrentCommandStartIndex = this.TextLength;
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            if (this.Size.Width > 0 && this.Size.Height > 0 && buffer.Length > 0)
            {
                string text = buffer.ToString();
                string plain = this.AppendAnsiText(text);
                this.UpdateLastLine(plain);

                // Clear the buffer
                buffer.Remove(0, buffer.Length);
            }
        }

        #endregion

        #region RichEdit font substitution

        // RICHEDIT auto-substitutes a *separate* font for characters it treats as
        // non-Latin (the IMF_AUTOFONT / IMF_DUALFONT language options). Box-drawing
        // glyphs (U+2500..U+257F, e.g. tree.exe output) fall in that bucket, so they
        // render in a different font than the ASCII text even though the console font
        // (Courier New) contains them. Clearing those options makes the control draw
        // everything in the one selected font.
        private const int WM_USER = 0x0400;
        private const int EM_SETLANGOPTIONS = WM_USER + 120;
        private const int EM_GETLANGOPTIONS = WM_USER + 121;
        private const int IMF_AUTOFONT = 0x0002;
        private const int IMF_AUTOFONTSIZEADJUST = 0x0010;
        private const int IMF_DUALFONT = 0x0080;

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int options = SendMessage(this.Handle, EM_GETLANGOPTIONS, IntPtr.Zero, IntPtr.Zero).ToInt32();
            options &= ~(IMF_AUTOFONT | IMF_AUTOFONTSIZEADJUST | IMF_DUALFONT);
            SendMessage(this.Handle, EM_SETLANGOPTIONS, IntPtr.Zero, (IntPtr)options);
        }

        #endregion

        #region ANSI colour rendering

        // A running cmd.exe writes to a redirected pipe, so console tools normally
        // turn colour OFF. CommandShellHost forces the common ones back on; this small
        // SGR interpreter turns their escape sequences into RichTextBox colour / bold /
        // underline and silently drops the non-colour sequences (cursor moves, erases)
        // so they never show up as literal "?[32m" garbage. Parser state lives in
        // fields, so a sequence split across two reads is still handled correctly.

        private enum AnsiState { Text, Esc, Csi, Osc, OscEsc }
        private AnsiState ansiState = AnsiState.Text;
        private readonly StringBuilder ansiSeq = new StringBuilder();
        private Nullable<Color> ansiFore;
        private Nullable<Color> ansiBack;
        private int ansiForeBase = -1;
        private bool ansiBold;
        private bool ansiUnderline;
        private bool ansiReverse;

        /// <summary>
        /// A carriage return has been seen and we do not yet know whether it starts a CRLF
        /// or is a bare CR asking for the line to be rewritten. Kept across calls because
        /// the pair can straddle two reads.
        /// </summary>
        private bool pendingCarriageReturn;

        private static readonly Color[] AnsiPalette = new Color[]
        {
            Color.FromArgb(0, 0, 0),       Color.FromArgb(205, 0, 0),
            Color.FromArgb(0, 205, 0),     Color.FromArgb(205, 205, 0),
            Color.FromArgb(0, 0, 238),     Color.FromArgb(205, 0, 205),
            Color.FromArgb(0, 205, 205),   Color.FromArgb(229, 229, 229),
            Color.FromArgb(127, 127, 127), Color.FromArgb(255, 0, 0),
            Color.FromArgb(0, 255, 0),     Color.FromArgb(255, 255, 0),
            Color.FromArgb(92, 92, 255),   Color.FromArgb(255, 0, 255),
            Color.FromArgb(0, 255, 255),   Color.FromArgb(255, 255, 255)
        };

        private void ResetAnsiState()
        {
            ansiState = AnsiState.Text;
            ansiSeq.Length = 0;
            ansiFore = null;
            ansiBack = null;
            ansiForeBase = -1;
            ansiBold = false;
            ansiUnderline = false;
            ansiReverse = false;
            pendingCarriageReturn = false;
            lineStartIndex = this.TextLength;
        }

        /// <summary>
        /// Appends text that may contain ANSI escape sequences: SGR sequences are
        /// rendered as colour, everything else is swallowed. Returns the plain text
        /// (escape codes removed) that was actually appended, for the caller's
        /// current-directory bookkeeping.
        /// </summary>
        private string AppendAnsiText(string text)
        {
            StringBuilder run = new StringBuilder(text.Length);
            StringBuilder plain = new StringBuilder(text.Length);
            int plainLineStart = 0;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                switch (ansiState)
                {
                    case AnsiState.Text:
                        if (this.pendingCarriageReturn)
                        {
                            this.pendingCarriageReturn = false;
                            if (c == '\n')
                            {
                                // An ordinary CRLF, possibly split across two reads.
                                run.Append('\n');
                                plain.Append('\n');
                                plainLineStart = plain.Length;
                                break;
                            }
                            // A bare CR: the program is redrawing the line it just wrote -
                            // a progress bar. Throw the old line away so the new frame
                            // replaces it instead of stacking up below it.
                            FlushRun(run);
                            EraseCurrentLine();
                            plain.Length = plainLineStart;
                        }

                        if (c == '\x1b') { ansiState = AnsiState.Esc; }
                        else if (c == '\r') { this.pendingCarriageReturn = true; }
                        else if (c == '\n')
                        {
                            run.Append('\n');
                            plain.Append('\n');
                            plainLineStart = plain.Length;
                        }
                        else if (c == '\t')
                        {
                            int spaces = TabWidth - (CurrentColumn(run) % TabWidth);
                            run.Append(' ', spaces);
                            plain.Append(' ', spaces);
                        }
                        else if (c == '\b')
                        {
                            if (run.Length > 0) { run.Length--; }
                            else { EraseLastCharacter(); }
                            if (plain.Length > plainLineStart) { plain.Length--; }
                        }
                        else if (c == '\a')
                        {
                            // Bell: nothing to draw. Printing it left a stray glyph.
                        }
                        else if (c == '\f')
                        {
                            FlushRun(run);
                            ClearScreen();
                            plain.Length = 0;
                            plainLineStart = 0;
                        }
                        else
                        {
                            run.Append(c);
                            plain.Append(c);
                        }
                        break;

                    case AnsiState.Esc:
                        if (c == '[') { ansiSeq.Length = 0; ansiState = AnsiState.Csi; }
                        else if (c == ']') { ansiSeq.Length = 0; ansiState = AnsiState.Osc; }
                        else { ansiState = AnsiState.Text; }
                        break;

                    case AnsiState.Csi:
                        if (c >= '\x40' && c <= '\x7e')
                        {
                            if (c == 'm')
                            {
                                FlushRun(run);
                                ApplySgr(ansiSeq.ToString());
                            }
                            else if (c == 'J' && FirstParameter(ansiSeq.ToString(), 0) >= 2)
                            {
                                // Erase display - what "cls" inside a batch file, and any
                                // program that repaints, actually emits.
                                FlushRun(run);
                                ClearScreen();
                                plain.Length = 0;
                                plainLineStart = 0;
                            }
                            else if ((c == 'K' && FirstParameter(ansiSeq.ToString(), 0) == 2) ||
                                     (c == 'G' && FirstParameter(ansiSeq.ToString(), 1) <= 1))
                            {
                                // Erase the line, or jump back to column 1 - both mean the
                                // line is about to be rewritten.
                                FlushRun(run);
                                EraseCurrentLine();
                                plain.Length = plainLineStart;
                            }
                            ansiSeq.Length = 0;
                            ansiState = AnsiState.Text;
                        }
                        else
                        {
                            ansiSeq.Append(c);
                        }
                        break;

                    case AnsiState.Osc:
                        if (c == '\x07') { ansiState = AnsiState.Text; }
                        else if (c == '\x1b') { ansiState = AnsiState.OscEsc; }
                        break;

                    case AnsiState.OscEsc:
                        ansiState = (c == '\\') ? AnsiState.Text : AnsiState.Osc;
                        break;
                }
            }
            FlushRun(run);
            return plain.ToString();
        }

        private void FlushRun(StringBuilder run)
        {
            if (run.Length == 0) return;
            AppendColouredRun(run.ToString());
            run.Length = 0;
        }

        /// <summary>
        /// Column the next character would land in, counting the text already written plus
        /// whatever is still buffered in the current run.
        /// </summary>
        private int CurrentColumn(StringBuilder run)
        {
            for (int i = run.Length - 1; i >= 0; i--)
            {
                if (run[i] == '\n') { return run.Length - i - 1; }
            }
            int column = this.TextLength - this.lineStartIndex + run.Length;
            return column < 0 ? 0 : column;
        }

        /// <summary>
        /// Reads the first numeric parameter of a CSI sequence, or the supplied default
        /// when it is absent ("ESC[J" means the same as "ESC[0J").
        /// </summary>
        private static int FirstParameter(string parameters, int fallback)
        {
            if (parameters.Length == 0) { return fallback; }
            int end = parameters.IndexOf(';');
            string first = (end < 0) ? parameters : parameters.Substring(0, end);
            int value;
            if (first.Length == 0 || !int.TryParse(first, out value)) { return fallback; }
            return value;
        }

        /// <summary>
        /// Removes the text written since the start of the current line, so the next
        /// characters redraw it.
        /// </summary>
        private void EraseCurrentLine()
        {
            if (this.lineStartIndex > this.TextLength) { this.lineStartIndex = this.TextLength; }
            if (this.TextLength > this.lineStartIndex)
            {
                this.ReadOnly = false;
                this.Select(this.lineStartIndex, this.TextLength - this.lineStartIndex);
                this.SelectedText = String.Empty;
                this.ReadOnly = true;
            }
            this.Select(this.TextLength, 0);
        }

        private void EraseLastCharacter()
        {
            if (this.TextLength > this.lineStartIndex)
            {
                this.ReadOnly = false;
                this.Select(this.TextLength - 1, 1);
                this.SelectedText = String.Empty;
                this.ReadOnly = true;
                this.Select(this.TextLength, 0);
            }
        }

        private void ClearScreen()
        {
            this.Clear();
            this.lineStartIndex = 0;
            this.CommandBrowserStartIndex = 0;
        }

        private void AppendColouredRun(string s)
        {
            Color fore;
            if (ansiForeBase >= 0 && ansiBold) { fore = AnsiPalette[ansiForeBase + 8]; }
            else if (ansiFore.HasValue) { fore = ansiFore.Value; }
            else { fore = this.ForeColor; }

            Color back = ansiBack.HasValue ? ansiBack.Value : this.BackColor;

            if (ansiReverse)
            {
                Color tmp = fore; fore = back; back = tmp;
            }

            int start = this.TextLength;
            this.AppendText(s);
            int len = this.TextLength - start;

            // Remember where the last line begins so a carriage return can rewrite it and
            // tabs can be expanded. The run never contains '\r', so its characters map one
            // to one onto the control's text.
            int lastNewline = s.LastIndexOf('\n');
            if (lastNewline >= 0) { this.lineStartIndex = start + lastNewline + 1; }

            if (len <= 0) return;

            this.Select(start, len);
            this.SelectionColor = fore;
            this.SelectionBackColor = back;

            FontStyle style = FontStyle.Regular;
            if (ansiBold) { style = style | FontStyle.Bold; }
            if (ansiUnderline) { style = style | FontStyle.Underline; }
            if (style == FontStyle.Regular)
            {
                this.SelectionFont = this.Font;
            }
            else
            {
                using (Font styled = new Font(this.Font, style))
                {
                    this.SelectionFont = styled;
                }
            }

            this.Select(this.TextLength, 0);
            this.SelectionColor = this.ForeColor;
            this.SelectionBackColor = this.BackColor;
            this.SelectionFont = this.Font;
        }

        private void ApplySgr(string paramString)
        {
            if (paramString.Length == 0) { paramString = "0"; }
            string[] parts = paramString.Split(';');
            for (int i = 0; i < parts.Length; i++)
            {
                int code;
                if (!int.TryParse(parts[i], out code)) { continue; }
                switch (code)
                {
                    case 0:
                        ansiFore = null; ansiBack = null; ansiForeBase = -1;
                        ansiBold = false; ansiUnderline = false; ansiReverse = false;
                        break;
                    case 1: ansiBold = true; break;
                    case 22: ansiBold = false; break;
                    case 4: ansiUnderline = true; break;
                    case 24: ansiUnderline = false; break;
                    case 7: ansiReverse = true; break;
                    case 27: ansiReverse = false; break;
                    case 39: ansiFore = null; ansiForeBase = -1; break;
                    case 49: ansiBack = null; break;
                    case 38:
                        {
                            Color fc;
                            if (TryReadExtended(parts, ref i, out fc)) { ansiFore = fc; ansiForeBase = -1; }
                        }
                        break;
                    case 48:
                        {
                            Color bc;
                            if (TryReadExtended(parts, ref i, out bc)) { ansiBack = bc; }
                        }
                        break;
                    default:
                        if (code >= 30 && code <= 37) { ansiForeBase = code - 30; ansiFore = AnsiPalette[code - 30]; }
                        else if (code >= 90 && code <= 97) { ansiForeBase = -1; ansiFore = AnsiPalette[code - 90 + 8]; }
                        else if (code >= 40 && code <= 47) { ansiBack = AnsiPalette[code - 40]; }
                        else if (code >= 100 && code <= 107) { ansiBack = AnsiPalette[code - 100 + 8]; }
                        break;
                }
            }
        }

        private static bool TryReadExtended(string[] parts, ref int i, out Color color)
        {
            color = Color.Black;
            if (i + 1 >= parts.Length) { return false; }
            string mode = parts[i + 1];
            if (mode == "5")
            {
                int n;
                if (i + 2 >= parts.Length || !int.TryParse(parts[i + 2], out n)) { return false; }
                i += 2;
                color = Xterm256(n);
                return true;
            }
            if (mode == "2")
            {
                int r, g, b;
                if (i + 4 >= parts.Length ||
                    !int.TryParse(parts[i + 2], out r) ||
                    !int.TryParse(parts[i + 3], out g) ||
                    !int.TryParse(parts[i + 4], out b)) { return false; }
                i += 4;
                color = Color.FromArgb(ClampByte(r), ClampByte(g), ClampByte(b));
                return true;
            }
            return false;
        }

        private static int ClampByte(int v)
        {
            if (v < 0) { return 0; }
            if (v > 255) { return 255; }
            return v;
        }

        private static Color Xterm256(int n)
        {
            if (n < 0) { n = 0; }
            if (n > 255) { n = 255; }
            if (n < 16) { return AnsiPalette[n]; }
            if (n >= 232)
            {
                int grey = 8 + (n - 232) * 10;
                return Color.FromArgb(grey, grey, grey);
            }
            int idx = n - 16;
            int[] steps = new int[] { 0, 95, 135, 175, 215, 255 };
            int r = idx / 36;
            int rem = idx % 36;
            int g = rem / 6;
            int b = rem % 6;
            return Color.FromArgb(steps[r], steps[g], steps[b]);
        }

        #endregion

        #region Methods - Displaying Text

        /// <summary>
        /// If provided Visual Studio command is a command requiring a filename, this method
        /// converts the filename to full path since Visual Studio's current directory
        /// may not match the current directory in the shell.
        /// </summary>
        /// <param name="fullCommand"></param>
        /// <returns></returns>
        private string AddDirectoryInformationToCommand(string fullCommand)
		{
			string [] commandWords = fullCommand.ToString().Split();
			string command = commandWords[0].ToLower(System.Globalization.CultureInfo.CurrentUICulture);
			string argument = "";
			if (commandWords.Length > 1)
			{
				argument = commandWords[1];
				if (Properties.Settings.Default.VisualStudioFileCommands.Contains(
                        command.TrimStart(this.shellHost.VisualStudioCommandEscapeCharacter)))
				{
                    // Without a working directory the argument cannot be made absolute;
                    // pass the command through untouched rather than throwing.
                    string workingDirectory = this.shellHost.GetCurrentWorkingDirectory(this.CurrentCommandLine);
                    if (workingDirectory != null)
                    {
                        argument = Path.Combine(workingDirectory, argument);
                        return command + " \"" + argument + "\"";
                    }
				}
			}
			
			return fullCommand;
		}
	
        

		#endregion

		#region Methods - Event Handlers for KeyDown and KeyPress events

        /// <summary>
        /// Handles KeyUp event. Forwards the event to IShellUI.KeyUp event
        /// if command browser is not visible and an application is running.
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void HandleKeyUp(object sender, KeyEventArgs e)
        {
            lock (this)
            {
                if (!commandBrowser.Visible && this.isApplicationRunning)
                {
                    if (keyUpShellUIStorage != null)
                    {
                        this.keyUpShellUIStorage.Invoke(this, e);
                    }
                }
            }
        }

        /// <summary>
        /// Handles KeyDown event.
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        /// <remarks>
        /// Nothing may escape from here. Key handling reaches into the file system, the
        /// hosted shell and Visual Studio's own automation objects, and this runs on the
        /// IDE's UI thread - an unhandled exception would close Visual Studio itself,
        /// losing the user's work. A dropped keystroke is the lesser evil.
        /// </remarks>
        void HandleKeyDown(object sender, KeyEventArgs e)
        {
            try
            {
            lock (this)
            {
                if (!commandBrowser.Visible && isApplicationRunning)
                {
                    if (keyDownShellUIStorage != null)
                    {
                        keyDownShellUIStorage.Invoke(this, e);
                    }
                    return;
                }

                e.Handled = true;

                // Handling keys for both command browser and shell text box.
                this.NavKeyDownHandling(sender, e);

                if (commandBrowser.Visible)
                    this.CommandBrowserKeyDownHandling(sender, e);
                else
                {
                    this.AutoCompleteKeyDownHandling(sender, e);
                    this.CtrlKeyDownHandling(sender, e);
                }

            }
            }
            catch (Exception)
            {
                e.Handled = true;
            }
		}

        private void NavKeyDownHandling(object sender, KeyEventArgs e)
        {
            switch (e.KeyData)
            {
                case Keys.Delete:
                    if (this.SelectionLength == 0 && this.SelectionStart >= this.CurrentCommandStartIndex &&
                        this.SelectionStart < this.TextLength)
                    {
                        this.Select(this.SelectionStart, 1);
                    }
                    this.DeleteSelection(null, null);
                    e.Handled = true;
                    break;

                case Keys.Back:
                    if (this.SelectionLength == 0 && this.SelectionStart > this.CurrentCommandStartIndex)
                    {
                        this.Select(this.SelectionStart - 1, 1);
                    }
                    this.DeleteSelection(null, null);
                    e.Handled = true;
                    break;

                case Keys.Left:
                    if (this.SelectionStart > this.CurrentCommandStartIndex)
                    {
                        this.Select(this.SelectionStart - 1, 0);
                    }
                    e.Handled = true;
                    break;

                case Keys.Right:
                    if (this.SelectionStart < this.TextLength && this.SelectionStart >= this.CurrentCommandStartIndex)
                    {
                        this.Select(this.SelectionStart + 1, 0);
                    }
                    e.Handled = true;
                    break;

                case Keys.End:
                    this.Select(this.TextLength, 0);
                    e.Handled = true;
                    break;

                case Keys.Home:
                    this.Select(this.CurrentCommandStartIndex, 0);
                    e.Handled = true;
                    break;

                case Keys.Escape:
                    if (!this.commandBrowser.Visible && this.CurrentCommandText.Length > 0)
                    {
                        this.Select(this.CurrentCommandStartIndex,
                            this.CurrentCommandText.Length);
                        this.DeleteSelection(sender, e);
                    }
                    break;

                default:
                    break;
            }
        }

        private void CommandBrowserKeyDownHandling(object sender, KeyEventArgs e)
        {
            switch (e.KeyData)
            {
                case Keys.Up:
                case Keys.Down:
                case Keys.PageDown:
                case Keys.PageUp:
                case Keys.Tab:
                case Keys.Tab | Keys.Shift:
                    commandBrowser.MoveSelection(e.KeyData);
                    CommandBrowserOnUserSelect(null, null);
                    break;

                case Keys.Escape:
                    this.CloseCommandBrowser();
                    break;

                case Keys.Space:
                    this.CommandBrowserOnUserSelect(null, null);
                    this.CloseCommandBrowser();
                    break;

                default:
                    break;
            }
        }

        private void AutoCompleteKeyDownHandling(object sender, KeyEventArgs e)
        {
            if (!(e.KeyData == Keys.Tab || (e.KeyData == (Keys.Tab | Keys.Shift))) && inAutoCompleteCycle)
            {
                /// If anything other than Tab or Shift + Tab is pressed, we can no longer be in
                /// auto complete cycle.
                this.inAutoCompleteCycle = false;
            }
            if (!(e.KeyData == Keys.Up || e.KeyData == Keys.Down) && this.inHistoryCycle)
            {
                // Likewise for history recall: anything else ends the cycle, so the next
                // Up re-reads the prefix from what is typed then.
                this.inHistoryCycle = false;
                this.history.Prefix = null;
            }
            /// Need to handle all key down events to avoid beeping of RichTextBox
            /// because it is set to readonly.
            switch (e.KeyData)
            {
                case Keys.Up:
                    CycleHistory(true);
                    e.Handled = true;
                    break;
                case Keys.Down:
                    CycleHistory(false);
                    e.Handled = true;
                    break;
                case Keys.Tab:
                    // Only stay in the cycle if a list was actually built, otherwise the
                    // next Tab would skip building one and walk a list that is not there.
                    this.inAutoCompleteCycle = CycleAutoComplete(true);
                    e.Handled = true;
                    break;
                case Keys.Tab | Keys.Shift:
                    this.inAutoCompleteCycle = CycleAutoComplete(false);
                    e.Handled = true;
                    break;
            };
        }

        /// <summary>
        /// Interrupts the running command, when the hosted shell supports it. Deliberately
        /// a cast rather than an IShellHost member: the interface is shared with the
        /// prebuilt PowerShellHost assembly, which would no longer implement it.
        /// </summary>
        private void SendInterruptToShell()
        {
            Hosts.CommandShellHost commandShell = this.shellHost as Hosts.CommandShellHost;
            if (commandShell != null)
            {
                commandShell.StopRunningCommand();
            }
        }

        /// <summary>
        /// Context menu entry for interrupting the running command - the same action as
        /// Ctrl+C on an empty selection, reachable without relying on key routing.
        /// </summary>
        private void StopRunningCommand(object sender, EventArgs e)
        {
            this.SendInterruptToShell();
        }

        private void CtrlKeyDownHandling(object sender, KeyEventArgs e)
        {
            switch (e.KeyData)
            {
                case Keys.C | Keys.Control:
                    // Copy stays the behaviour whenever there is a selection; only the
                    // otherwise-dead case (Ctrl+C with nothing selected, which used to do
                    // nothing at all) interrupts the running command. This is what
                    // Windows Terminal and the VS Code terminal do.
                    if (this.SelectionLength > 0)
                    {
                        this.CopyText(null, null);
                    }
                    else
                    {
                        this.SendInterruptToShell();
                    }
                    break;

                case Keys.Cancel | Keys.Control:
                    this.SendInterruptToShell();
                    break;

                case Keys.X | Keys.Control:
                    this.CutText(null, null);
                    break;

                case Keys.A | Keys.Control:
                case Keys.E | Keys.Control:
                case Keys.L | Keys.Control:
                case Keys.R | Keys.Control:
                    e.Handled = false;
                    break;

                case Keys.V | Keys.Control:
                    this.PasteText(null, null);
                    break;

                // The console-style clipboard bindings, which did nothing at all before.
                case Keys.Insert | Keys.Shift:
                    this.PasteText(null, null);
                    break;

                case Keys.Insert | Keys.Control:
                    this.CopyText(null, null);
                    break;

                default:
                    break;
            }
        }
        
        /// <summary>
        /// Handles key press event. If an application is running on the shell and ReadLine call is not active
        /// key presses are ignored, instead key down/key up event is handled by the shell host.
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void HandleKeyPressEvent(object sender, KeyPressEventArgs e)
        {
            try
            {
            if (this.SelectionStart < this.CurrentCommandStartIndex &&
                !Char.IsControl(e.KeyChar) &&
                (!this.isApplicationRunning || this.inReadLine))
            {
                // Typing after clicking somewhere in the scrollback used to be swallowed.
                // Jump to the prompt and take the keystroke, like a real terminal.
                this.Select(this.TextLength, 0);
            }

            if (this.SelectionStart >= this.CurrentCommandStartIndex &&
                (!this.isApplicationRunning || this.inReadLine))
            {
                lock (this)
                {
                    if (Char.IsLetterOrDigit(e.KeyChar) ||
                        Char.IsPunctuation(e.KeyChar) ||
                        Char.IsSeparator(e.KeyChar) ||
                        Char.IsSymbol(e.KeyChar))
                    {
                        e.Handled = true;
                        this.SelectedText = e.KeyChar.ToString();
                        UpdateCommandBrowser();
                        if (e.KeyChar == this.shellHost.VisualStudioCommandEscapeCharacter &&
                            this.SelectionStart == this.CurrentCommandStartIndex + 1)
                        {
                            ShowCommandBrowser(true);
                        }
                        
                    }
                    else if (e.KeyChar == (char)13)
                    {
                        this.IssueCommand();
                        e.Handled = true;
                    }

                    if (this.SelectionStart <= this.CommandBrowserStartIndex)
                    {
                        this.CloseCommandBrowser();
                    }
                }
            }
            }
            catch (Exception)
            {
                // See HandleKeyDown: an exception reaching Visual Studio's UI thread from
                // an add-in closes the IDE.
                e.Handled = true;
            }

        }

        /// <summary>
        /// Issues to current command to either shell host or Visual Studio.
        /// </summary>
        private void IssueCommand()
        {
            lock (this.syncObject)
            {
                /// Handling enter key
                history.ResetList();
            }
            string command = this.CurrentCommandText;
            this.CloseCommandBrowser();
            if (this.inReadLine)
            {
                /// Send current line to shell host
                lock (this.readLineBuffer) 
                {
                    this.readLineBuffer.Add(command);
                    this.lineCompleted.Set();
                }
                this.inReadLine = false;
                return;
            } else if (command.Trim().Equals("cls", StringComparison.InvariantCultureIgnoreCase)) {
                /// Handle "cls" command specially
                this.Clear();
                this.ResetAnsiState();
                this.shellHost.ExecuteCommand(String.Empty);
            }
            else if (command.StartsWith(shellHost.VisualStudioCommandEscapeCharacter.ToString()))
            {
                if (ExtensibilityObject != null)
                {
                    command = this.shellHost.ExpandEnvironmentVariables(command);
                    string vsCommand = this.AddDirectoryInformationToCommand(command.Trim());
                    int spaceIndex = vsCommand.IndexOf(" ");
                    try
                    {
                        if (spaceIndex == -1)
                            ExtensibilityObject.ExecuteCommand(vsCommand.Substring(1, vsCommand.Length - 1), "");
                        else
                            ExtensibilityObject.ExecuteCommand(vsCommand.Substring(1, spaceIndex), vsCommand.Substring(spaceIndex, vsCommand.Length - spaceIndex));
                    }
                    catch (COMException ex)
                    {
                        this.WriteLine(String.Empty);
                        this.WriteLine(ex.Message);
                    }
                    finally
                    {
                        this.AddText(Environment.NewLine);
                        this.shellHost.ExecuteCommand("");
                    }
                }
            }
            else
            {
                AddText(Environment.NewLine);
                this.shellHost.ExecuteCommand(command);
            }
            if (!String.IsNullOrEmpty(command))
            {
                lock (this.syncObject)
                {
                    // Don't stack repeats: running the same command three times should
                    // still be one Up away, not three.
                    if (history.First == null || !history.First.Value.Equals(command))
                    {
                        history.AddFirst(command);
                    }
                    history.ResetPosition();
                }
            }
        }
		#endregion

		#region Methods - AutoComplete and History management

		/// <summary>
		/// Gets the next or previous entry from the auto complete list
		/// </summary>
		/// <param name="forward">True if the next entry should be retrieved</param>
        /// <returns>
        /// True if a completion list is now available to cycle through. The caller must
        /// not mark the cycle as active otherwise: the list would still be missing on the
        /// next Tab, and walking it would throw.
        /// </returns>
        /// <remarks>
        /// Completion walks the file system with text scraped off the console, so a
        /// mistyped path ("cd nosuch\x"), a redirection character ("echo a&gt;b") or a
        /// directory that vanished under us can all throw. This runs on the UI thread of
        /// Visual Studio's own process, where anything that escapes takes the IDE down,
        /// so every failure is swallowed and Tab simply does nothing.
        /// </remarks>
        private bool CycleAutoComplete(bool forward)
        {
            try
            {
                this.CycleAutoCompleteCore(forward);
                return this.autoList != null;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private void CycleAutoCompleteCore(bool forward)
		{
			bool isCDCase = false;

            //TODO: Replace with smart split (takes care of the quotes as well)
            int lastArgumentIndex = 0;
            string[] selectedWords = Utils.SplitCommand(this.CurrentCommandText, out lastArgumentIndex);
			string selectedCommand = (selectedWords.Length > 1) ? selectedWords[0] : null;
			string selectedArgument = "";
            string selectedFilteredArgument = "";
            string directoryToUse;

            if (selectedWords.Length > 0)
			{
                selectedArgument = selectedWords[selectedWords.Length - 1];
                selectedFilteredArgument = selectedWords[selectedWords.Length - 1].Replace("\"", String.Empty);

			}

            directoryToUse = this.GetAutoCompleteDir(ref selectedFilteredArgument);
            
            if (directoryToUse == null)
            {
                return;
            }

            int constantPartLength = lastArgumentIndex; // this.CurrentCommandText.Length - selectedArguement.Length;
			int specialCaseIndex = matchDirectoryForStrings.IndexOf(selectedCommand);

			if ( specialCaseIndex!= -1)
			{
				isCDCase = true;
			}

            VSCmdShell.AutoCompleteCollection.AutoCompleteTypes searchFlag = isCDCase ? AutoCompleteCollection.AutoCompleteTypes.Directories : AutoCompleteCollection.AutoCompleteTypes.Both;
			/// If this is first time user is pressing Tab after other keys, setup the auto complete list.
            if (!this.inAutoCompleteCycle)
            {
                this.commandBrowser.Items.Clear();
                if (autoList == null)
                {
                    this.autoList = new AutoCompleteCollection(directoryToUse, selectedFilteredArgument, searchFlag);
                }
                else
                {
                    autoList.SetupList(directoryToUse, selectedFilteredArgument, searchFlag);
                }

                /* Using command browser
                if (autoList.Count > 0)
                {
                    string prefix = String.Empty;
                    if (selectedArgument.IndexOf(Path.DirectorySeparatorChar) >= 0)
                    {
                        prefix = selectedArgument.Substring(0, selectedArgument.LastIndexOf(Path.DirectorySeparatorChar)) +
                            Path.DirectorySeparatorChar;
                    }
                    
                    foreach (System.IO.FileSystemInfo entry in autoList)
                    {
                        if (!String.IsNullOrEmpty(entry.Name))
                        {
                            string value = prefix + entry.Name;
                            this.commandBrowser.Items.Add(value);
                        }
                    }
                    int oldSelection = this.SelectionStart;
                    Select(TextLength - this.CurrentCommandText.Length + constantPartLength, 0);
                    this.ShowCommandBrowser(false);
                    Select(oldSelection, 0);
                }
                */
            }

            // The list is only built when a cycle starts; if that attempt failed there is
            // nothing to walk through.
            if (autoList == null)
            {
                return;
            }

            string last = autoList.GetEntry(forward);

            if (!String.IsNullOrEmpty(last))
            {
                /// Auto complete entry returns only the filename or directory name.
                /// If the argument being replaced is actually a path, only
                /// the last part of the path has to be replaced.
                Select(TextLength - this.CurrentCommandText.Length + constantPartLength, selectedArgument.Length);
                if (selectedArgument.IndexOf(Path.DirectorySeparatorChar) >= 0)
                {
                    last = selectedArgument.Substring(0, selectedArgument.LastIndexOf(Path.DirectorySeparatorChar)) +
                        Path.DirectorySeparatorChar + last;
                }
                SelectedText = last;
            }
        }

        /// <summary>
        /// Gets the current directory to look for auto complete entries
        /// </summary>
        /// <param name="argument">Argument to be replaced</param>
        /// <returns>Full directory path (it can be a network link: \\server\directory\), null is returned if auto complete
        /// operation should be aborted</returns>
        private string GetAutoCompleteDir(ref string argument)
        {
            string directory;
            if (String.IsNullOrEmpty(argument))
            {
                directory = this.shellHost.GetCurrentWorkingDirectory(this.CurrentCommandLine);
            }
            else
            {
                //Check if argument is a UNC patch
                if (argument.StartsWith(@"\\"))
                {
                    if (argument.Length == 2 || argument.IndexOf(@"\", 2) < 0)
                    {
                        directory = null;
                    }
                    else
                    {
                        directory = Path.GetDirectoryName(argument);
                        argument = Path.GetFileName(argument);
                    }
                }
                //Argument is a regular path
                else
                {
                    directory = Path.GetDirectoryName(argument);
                    /// If directory is null, it means it is already rooted
                    if (directory != null)
                    {
                        // The working directory is only a guess parsed off the prompt and
                        // may be unavailable (see CommandShellHost.GetCurrentWorkingDirectory);
                        // without it a relative argument cannot be resolved, so give up
                        // rather than feed null to Path.Combine, which throws.
                        string workingDirectory = this.shellHost.GetCurrentWorkingDirectory(this.CurrentCommandLine);
                        if (workingDirectory == null)
                        {
                            return null;
                        }
                        if (directory.StartsWith(@"\"))
                        {
                            directory = Path.Combine(Path.GetPathRoot(workingDirectory), directory);
                        }
                        else
                        {
                            directory = Path.Combine(workingDirectory, directory);
                        }
                    }
                    else
                    {
                        directory = argument;
                    }
                    argument = Path.GetFileName(argument);

                }
            }
            return directory;
        }

        /// <summary>
        /// Cycles the command history and replaces the current command with the next entry.
        /// </summary>
        /// <param name="getNext">set to True if history should be cycled in forward direction.</param>
		private void CycleHistory(bool getNext)
		{
            lock (this.syncObject)
            {
                if (!this.inHistoryCycle)
                {
                    // Recall is filtered by whatever has been typed so far: type "git",
                    // press Up, and only previous git commands come back. The collection
                    // has always supported this - nothing ever set the prefix.
                    this.history.Prefix = this.CurrentCommandText;
                    this.inHistoryCycle = true;
                }
                Select(TextLength - this.CurrentCommandText.Length, this.CurrentCommandText.Length);
                string last = history.GetHistoryEntry(getNext);
                SelectedText = last;
		    }
        }

        #region Persistent history

        private const int MaximumHistoryEntries = 500;

        private static string HistoryFilePath
        {
            get
            {
                return Path.Combine(
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                        "VSCmdShell"),
                    "history.txt");
            }
        }

        /// <summary>
        /// Restores the previous session's command history. Stored newest first, so
        /// replaying it backwards through AddFirst preserves the original order.
        /// </summary>
        private void LoadHistory()
        {
            try
            {
                string path = HistoryFilePath;
                if (!File.Exists(path)) { return; }
                string[] lines = File.ReadAllLines(path);
                for (int i = lines.Length - 1; i >= 0; i--)
                {
                    if (lines[i].Length > 0) { this.history.AddFirst(lines[i]); }
                }
                this.history.ResetPosition();
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (ArgumentException) { }
            catch (System.Security.SecurityException) { }
        }

        private void SaveHistory()
        {
            try
            {
                string path = HistoryFilePath;
                string directory = Path.GetDirectoryName(path);
                if (!Directory.Exists(directory)) { Directory.CreateDirectory(directory); }
                using (StreamWriter writer = new StreamWriter(path, false, Encoding.UTF8))
                {
                    int written = 0;
                    for (LinkedListNode<string> node = this.history.First;
                         node != null && written < MaximumHistoryEntries;
                         node = node.Next, written++)
                    {
                        writer.WriteLine(node.Value);
                    }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (ArgumentException) { }
            catch (System.Security.SecurityException) { }
        }

        #endregion

		#endregion

		#region Methods - Intellisense browser

        /// <summary>
        /// Filters the entries in command browser to match what user is typing.
        /// </summary>
        private void UpdateCommandBrowser()
        {
            if (this.commandBrowser.Visible)
            {
                commandBrowser.Filter(Text.Substring(CommandBrowserStartIndex));
            }
        }

        /// <summary>
        /// Shows the command browser to user.
        /// </summary>
        /// <param name="afterKeyPress">If true, the last character will become part of the text user is completing.</param>
        private void ShowCommandBrowser(bool afterKeyPress)
        {
            if (commandBrowser != null)
            {
                Point browserLocation = GetPositionFromCharIndex(this.TextLength - 1);
                browserLocation = this.PointToScreen(browserLocation);
                
                if (commandBrowser.Items.Count == 0)
                {
                    foreach (Command cmd in this.ExtensibilityObject.Commands)
                    {
                        if (!String.IsNullOrEmpty(cmd.Name))
                        {
                            this.commandBrowser.Items.Add(this.shellHost.VisualStudioCommandEscapeCharacter + cmd.Name);
                        }
                    }
                }
                this.CommandBrowserStartIndex = this.SelectionStart;
                if (afterKeyPress) this.CommandBrowserStartIndex--;
                commandBrowser.ShowBrowser(browserLocation, this.FontHeight);
                this.UpdateCommandBrowser();
                this.Focus();
            }
        }

        /// <summary>
        /// This method is invoked when user selects an item in the command browser. Selected text
	/// is shown on the shell window as well replacing what user was completing.
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
		private void CommandBrowserOnUserSelect(object sender, EventArgs e)
		{
            if (this.CommandBrowserStartIndex < this.TextLength)
            {
                Select(this.CommandBrowserStartIndex, TextLength - this.CommandBrowserStartIndex);
                string selectedString = commandBrowser.SelectedString;
                if (!selectedString.StartsWith(shellHost.VisualStudioCommandEscapeCharacter.ToString()) &&
                    selectedString.Contains(" "))
                {
                    selectedString = selectedString.Replace("\"", String.Empty);
                    selectedString = "\"" + selectedString + "\"";
                }
                SelectedText = selectedString;
            }
		}

        /// <summary>
        /// Closes the instelli sense browser window.
        /// </summary>
        public void CloseCommandBrowser()
        {
            commandBrowser.Visible = false;
        }

		#endregion

        #region IShellUI Members

        private event KeyEventHandler keyDownShellUIStorage;
        private event KeyEventHandler keyUpShellUIStorage;

        event KeyEventHandler IShellUI.KeyDown
        {
            add { this.keyDownShellUIStorage += value; }
            remove {
                this.keyDownShellUIStorage -= value;
            }
        }

        event KeyEventHandler IShellUI.KeyUp
        {
            add {
                this.keyUpShellUIStorage += value;
            }
            remove {
                this.keyUpShellUIStorage -= value;
            }
        }

        public bool ApplicationRunning
        {
            set {
                this.isApplicationRunning = value;
            }
            get
            {
                return this.isApplicationRunning;
            }
        }

        public int WindowHeight
        {
            get
            {
                return this.Height / this.Font.Height;
            }
        }

        public int WindowWidth
        {
            get
            {
                using (Graphics g = this.CreateGraphics())
                {
                    SizeF fontSize = g.MeasureString(Strings.FontWidthMeasureString, this.Font);
                    return (int)((float)this.Width * (float)(Strings.FontWidthMeasureString.Length)/ fontSize.Width);
                }
            }
        }

        public void WriteLine(string value)
        {
            lock (this.syncObject)
            {
                this.AddText(value + Environment.NewLine);
            }
        }

        public void Write(string value)
        {
            lock (this.syncObject)
            {
                this.AddText(value);
            }
        }

        /// <summary>
        /// Reads a new line from user input. This method will block until a new line is entered.
        /// </summary>
        /// <returns>Line entered by user</returns>
        /// <exception cref="ShellHostException"></exception>
        public string ReadLine()
        {
            this.inReadLine = true;
            this.lineCompleted.WaitOne();
            this.lineCompleted.Reset();
            lock (this.readLineBuffer)
            {
                if (this.readLineBuffer.Count > 0)
                {
                    string lastValue = this.readLineBuffer[0];
                    this.readLineBuffer.RemoveAt(0);
                    return lastValue;
                }
                else
                {
                    throw new ShellHostException();
                }
            }
        }

        #endregion
  
    }
}
