// Copyright (C) Microsoft Corporation. All rights reserved.

using System;
using System.Collections.Generic;
using System.Text;
using System.Diagnostics;
using Microsoft.Win32;
using System.Text.RegularExpressions;
using System.Threading;
using System.IO;
using System.Runtime.InteropServices;

namespace Microsoft.VSPowerToys.VSCmdShell.Hosts
{
    /// <summary>
    /// Implementation of IShellHost for Windows Command Shell (cmd.exe)
    /// </summary>
    /// <remarks>
    /// To host cmd.exe, an actual cmd.exe process is started where its output, input and error streams are redirected to stream properties
    /// required by IShellHost.To issue commands to shell, that command is directly written in to input stream. 
    /// 
    /// When we keep a running copy of cmd.exe, we gain the capability to allow environment variables that user set during shell interaction
    /// to be persistent. But we are not allowed to access those environment variables using Process object, thus ExpandEnvironmentVariables
    /// method is not implemented for cmd.exe host.
    /// </remarks>
    public class CommandShellHost : IShellHost
    {

        #region Private Variables

        /// <summary>
        /// Object referring to running copy of cmd.exe
        /// </summary>
        private Process shellProcess;

        // Sized for throughput: every completed read costs a marshalled call to the UI
        // thread, so 1 KB buffers turned a big "type" or a verbose build into thousands of
        // round-trips and made the IDE crawl - and, because the pipe backpressures, the
        // child ran no faster than the panel could repaint.
        private byte[] errorBuffer = new byte[32768];

        private byte[] outputBuffer = new byte[32768];

        /// <summary>
        /// Stateful decoders for the redirected output/error streams. Unlike calling
        /// Encoding.GetString on each 1024-byte chunk, a stateful Decoder holds back the
        /// trailing bytes of a multi-byte character that lands on a read boundary and
        /// completes it on the next chunk - so UTF-8 box-drawing glyphs (tree.exe) and
        /// DBCS text no longer break into a replacement character mid-stream.
        /// </summary>
        private Decoder outputDecoder;

        private Decoder errorDecoder;

        /// <summary>
        /// Shell UI interface object
        /// </summary>
        private IShellUI shellUI;

        /// <summary>
        /// Last command executed by user
        /// </summary>
        private string lastCommand;

        /// <summary>
        /// Last directory successfully parsed out of a prompt line, used as the fallback
        /// when the current line is not a prompt (see GetCurrentWorkingDirectory).
        /// </summary>
        private string lastKnownDirectory;

        /// <summary>
        /// Scratch batch file used to carry non-ASCII commands (see WriteCommandBatch).
        /// </summary>
        private string commandBatchPath;

        /// <summary>
        /// Object to be used for thread syncing
        /// </summary>
        private object syncObject = new Object();
        #endregion

        #region Properties

        private System.IO.StreamWriter InputStream
        {
            get
            {
                if (this.shellProcess != null)
                {
                    return this.shellProcess.StandardInput;
                }
                else
                {
                    throw new InvalidOperationException();
                }
            }
        }

        #endregion

        #region IShellHost Members

        public string ShellName
        {
            get
            {
                return "Windows Command Shell (cmd.exe)";
            }
        }

        public char VisualStudioCommandEscapeCharacter
        {
            get
            {
                return '!';
            }
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        private static extern uint GetOEMCP();

        /// <summary>
        /// The encoding cmd.exe uses for its redirected I/O: the system OEM code page.
        /// Under the Windows "UTF-8 worldwide" beta that is 65001, for which we use a
        /// BOM-less UTF-8; otherwise the OEM SBCS code page (866, 850, ...). This keeps
        /// output - and typed non-ASCII paths - correct on any system, not just UTF-8.
        /// </summary>
        private static Encoding GetCmdEncoding()
        {
            try
            {
                int cp = (int)GetOEMCP();
                if (cp == 65001) { return new UTF8Encoding(false); }
                return Encoding.GetEncoding(cp);
            }
            catch { return new UTF8Encoding(false); }
        }

        /// <summary>
        /// True when the command cannot be written to cmd.exe's redirected stdin directly.
        /// With the console in UTF-8 (the "Beta: use Unicode UTF-8 worldwide" option, where
        /// GetOEMCP reports 65001) cmd.exe cannot decode non-ASCII from a *pipe*: every
        /// such byte comes back as U+FFFD, whatever encoding it was written in. Typed
        /// Cyrillic, umlauts and accents were therefore mangled. Single-byte consoles are
        /// unaffected, so the workaround below is used only where it is needed.
        /// </summary>
        private static bool RequiresBatchIndirection(string command)
        {
            if (string.IsNullOrEmpty(command)) { return false; }
            if (GetOEMCP() != 65001) { return false; }
            for (int i = 0; i < command.Length; i++)
            {
                if (command[i] > 127) { return true; }
            }
            return false;
        }

        /// <summary>
        /// Writes the command to a UTF-8 batch file that can be invoked with a pure-ASCII
        /// "call". Reading a batch file goes through cmd's file parser rather than the
        /// broken pipe path, so the text survives intact; "call" keeps it in the same
        /// shell, so cd, set and friends still affect the session.
        /// </summary>
        private string WriteCommandBatch(string command)
        {
            try
            {
                if (this.commandBatchPath == null)
                {
                    this.commandBatchPath = Path.Combine(Path.GetTempPath(),
                        "VSCmdShell-" + Process.GetCurrentProcess().Id.ToString() +
                        "-" + this.GetHashCode().ToString("X") + ".cmd");
                }
                // No BOM: cmd would treat it as part of the first command.
                using (StreamWriter batch = new StreamWriter(this.commandBatchPath, false, new UTF8Encoding(false)))
                {
                    // Suppress the batch's own line echo - the shell echoes the "call"
                    // itself, and ECHO is restored when the batch returns.
                    batch.WriteLine("@echo off");
                    batch.WriteLine(command);
                }
                return this.commandBatchPath;
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        public void ExecuteCommand(string command)
        {
            string wireCommand = command;
            if (RequiresBatchIndirection(command))
            {
                string batch = WriteCommandBatch(command);
                if (batch != null) { wireCommand = "call \"" + batch + "\""; }
            }

            // Remember what actually goes down the pipe, including its newline: cmd echoes
            // it back and OnOutputInput strips that echo so it is not shown twice.
            lastCommand = wireCommand + "\r\n";

            //Send the command in the console's own code page (see GetCmdEncoding).
            StreamWriter writer = new StreamWriter(this.InputStream.BaseStream, GetCmdEncoding());
            writer.WriteLine(wireCommand);
            writer.Flush();
        }

        /// <remarks>
        /// Currently this is not implemented completely for cmd.exe host because there is no
        /// way to access environment variables within the shell process
        /// without executing: echo input command on the shell itself.
        /// 
        /// Currently only the environment variables from VS process is being read
        /// </remarks>
        public string ExpandEnvironmentVariables(string input)
        {
            return System.Environment.ExpandEnvironmentVariables(input);
        }

        /// <summary>
        /// Locates vsvars32.bat so the shell starts with the Visual Studio build tools on
        /// PATH. The add-in supports both VS2005 (8.0) and VS2008 (9.0), so probe the
        /// newer version first and fall back; returns null when neither is installed (or
        /// the registry is unreadable), in which case a plain cmd.exe is started instead.
        /// This must not throw: it runs while the tool window is being created.
        /// </summary>
        private static string FindVsVarsBatch()
        {
            string[] versions = new string[] { "9.0", "8.0" };
            for (int i = 0; i < versions.Length; i++)
            {
                RegistryKey key = null;
                try
                {
                    key = Registry.LocalMachine.OpenSubKey("SOFTWARE\\Microsoft\\VisualStudio\\" + versions[i]);
                    if (key == null) { continue; }
                    string installDir = key.GetValue("InstallDir") as string;
                    // InstallDir points at ...\Common7\IDE\ - strip "\IDE\" to reach
                    // ...\Common7, where the tools directory lives next to it.
                    if (string.IsNullOrEmpty(installDir) || installDir.Length < 6) { continue; }
                    string batch = installDir.Substring(0, installDir.Length - 5) + "\\tools\\vsvars32.bat";
                    if (File.Exists(batch)) { return batch; }
                }
                catch (System.Security.SecurityException) { }
                catch (UnauthorizedAccessException) { }
                catch (IOException) { }
                finally
                {
                    if (key != null) { key.Close(); }
                }
            }
            return null;
        }

        public void InitializeShellProcess(IShellUI ui, string startingDirectory)
        {
            lock (this.syncObject)
            {
                this.shellUI = ui;

                // Create cmd.exe, turning off the window and redirecting I/O to us
                ProcessStartInfo info = new ProcessStartInfo("cmd.exe");

                // Everything after /k is wrapped in one pair of quotes, which cmd strips:
                // the opening quote sits right after /k and the closing one is supplied by
                // the trailing "set /p" segment below.
                List<string> segments = new List<string>();

                string vsVarsBatch = FindVsVarsBatch();
                if (vsVarsBatch != null)
                {
                    segments.Add("\"" + vsVarsBatch + "\"");
                }

                if (!string.IsNullOrEmpty(startingDirectory) && System.IO.Directory.Exists(startingDirectory))
                {
                    segments.Add("pushd \"" + startingDirectory + "\"");
                }

                // Consume the stray UTF-8 BOM that .NET flushes onto cmd.exe's stdin at
                // Process.Start: this in-line "set /p" silently reads that first line (the
                // primer below completes it with a newline), so the BOM never corrupts the
                // user's first real command - and, unlike a separate primer command, it
                // produces no extra prompt.
                segments.Add("set /p _grdjunk=");

                info.Arguments = "/k \"" + string.Join(" & ", segments.ToArray()) + "\"";


                info.CreateNoWindow = true;
                info.RedirectStandardError = true;
                info.RedirectStandardInput = true;
                info.RedirectStandardOutput = true;
                info.UseShellExecute = false;
                info.StandardOutputEncoding = GetCmdEncoding();
                info.StandardErrorEncoding = GetCmdEncoding();

                // Our stdout/stderr are redirected pipes, so console tools normally turn
                // colour OFF (isatty() is false). Force the common ones back on for this
                // cmd session only: CLICOLOR_FORCE / FORCE_COLOR are honoured by many
                // tools, and the GIT_CONFIG_* trio injects "color.ui=always" for git
                // (2.31+) without touching the user's global config. ShellTextBox renders
                // the resulting ANSI escape sequences as colour.
                info.EnvironmentVariables["CLICOLOR_FORCE"] = "1";
                info.EnvironmentVariables["FORCE_COLOR"] = "1";
                info.EnvironmentVariables["GIT_CONFIG_COUNT"] = "1";
                info.EnvironmentVariables["GIT_CONFIG_KEY_0"] = "color.ui";
                info.EnvironmentVariables["GIT_CONFIG_VALUE_0"] = "always";

                // The shell's console has no window, so anything that stops to ask for
                // credentials on it hangs with nothing to type into and no way to tell why.
                // Make git report the failure instead; the credential manager's own GUI
                // prompt is unaffected, since that is not a terminal prompt.
                info.EnvironmentVariables["GIT_TERMINAL_PROMPT"] = "0";

                this.shellProcess = System.Diagnostics.Process.Start(info);

                // Fresh stateful decoders for this process's redirected streams (see the
                // field comment): they carry an unfinished multi-byte character across a
                // read boundary instead of emitting a replacement character for it.
                Encoding streamEncoding = GetCmdEncoding();
                this.outputDecoder = streamEncoding.GetDecoder();
                this.errorDecoder = streamEncoding.GetDecoder();

                // .NET flushes a UTF-8 BOM onto cmd.exe's stdin at Process.Start (under the
                // Windows UTF-8 beta Console.InputEncoding is UTF-8 *with* a BOM and cannot be
                // changed in this console-less process). Send a newline so the in-line
                // "set /p" in the command line above consumes that stray BOM line silently.
                // The user's first real command then stays clean and no extra prompt appears.
                try
                {
                    StreamWriter primer = new StreamWriter(this.InputStream.BaseStream, GetCmdEncoding());
                    primer.WriteLine();
                    primer.Flush();
                }
                catch { }

                this.shellProcess.EnableRaisingEvents = true;
                this.InputStream.AutoFlush = true;
                this.shellProcess.Exited += new EventHandler(ProcessExited);
                this.ErrorBeginRead();
                this.OutputBeginRead();
            }
        }

        #region Interrupting a running command

        // cmd.exe is started with CreateNoWindow, which still gives it a real (invisible)
        // console. Visual Studio is a GUI process with no console of its own, so it can
        // attach to that console and raise Ctrl+C there - the only way to interrupt a
        // running command without killing the shell and losing the session's environment
        // and working directory. The event reaches every process on the console including
        // ourselves, hence the null handler that makes this process ignore it.
        private const uint CTRL_C_EVENT = 0;

        private delegate bool ConsoleCtrlDelegate(uint ctrlType);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool AttachConsole(uint dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool FreeConsole();

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetConsoleCtrlHandler(ConsoleCtrlDelegate handlerRoutine, bool add);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GenerateConsoleCtrlEvent(uint dwCtrlEvent, uint dwProcessGroupId);

        private const uint TH32CS_SNAPPROCESS = 2;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct PROCESSENTRY32
        {
            public uint dwSize;
            public uint cntUsage;
            public uint th32ProcessID;
            public IntPtr th32DefaultHeapID;
            public uint th32ModuleID;
            public uint cntThreads;
            public uint th32ParentProcessID;
            public int pcPriClassBase;
            public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szExeFile;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr CreateToolhelp32Snapshot(uint dwFlags, uint th32ProcessID);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern bool Process32First(IntPtr hSnapshot, ref PROCESSENTRY32 lppe);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern bool Process32Next(IntPtr hSnapshot, ref PROCESSENTRY32 lppe);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        /// <summary>
        /// Returns the ids of every process descending from the given one. .NET 2.0 has no
        /// Process.Parent, so walk a toolhelp snapshot: collect child-of relations, then
        /// expand transitively because cmd.exe often spawns through intermediaries.
        /// </summary>
        private static List<int> GetDescendantProcessIds(int rootId)
        {
            List<int> descendants = new List<int>();
            List<int> ids = new List<int>();
            List<int> parents = new List<int>();

            IntPtr snapshot = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
            if (snapshot == IntPtr.Zero || snapshot == new IntPtr(-1)) { return descendants; }
            try
            {
                PROCESSENTRY32 entry = new PROCESSENTRY32();
                entry.dwSize = (uint)Marshal.SizeOf(typeof(PROCESSENTRY32));
                if (!Process32First(snapshot, ref entry)) { return descendants; }
                do
                {
                    // conhost.exe is a child of the console owner, not something the user
                    // ran: counting it would make an idle prompt look busy, and killing it
                    // would tear down the console the shell is attached to.
                    if (!string.Equals(entry.szExeFile, "conhost.exe", StringComparison.OrdinalIgnoreCase))
                    {
                        ids.Add((int)entry.th32ProcessID);
                        parents.Add((int)entry.th32ParentProcessID);
                    }
                }
                while (Process32Next(snapshot, ref entry));
            }
            finally
            {
                CloseHandle(snapshot);
            }

            descendants.Add(rootId);
            // Repeat until nothing new turns up: each pass picks up one more generation.
            bool grew = true;
            while (grew)
            {
                grew = false;
                for (int i = 0; i < ids.Count; i++)
                {
                    if (descendants.Contains(parents[i]) && !descendants.Contains(ids[i]))
                    {
                        descendants.Add(ids[i]);
                        grew = true;
                    }
                }
            }
            descendants.Remove(rootId);
            return descendants;
        }

        /// <summary>
        /// Stops whatever command is running in the shell while keeping cmd.exe - and with
        /// it the session's environment, history and working directory - alive. Tries the
        /// polite console Ctrl+C first so the program can clean up after itself, and
        /// terminates any child that ignores it.
        /// </summary>
        /// <returns>True if something was actually running and has been stopped.</returns>
        public bool StopRunningCommand()
        {
            Process process;
            lock (this.syncObject)
            {
                process = this.shellProcess;
            }
            if (process == null) { return false; }

            int shellId;
            try
            {
                if (process.HasExited) { return false; }
                shellId = process.Id;
            }
            catch (InvalidOperationException) { return false; }

            List<int> children = GetDescendantProcessIds(shellId);
            if (children.Count == 0)
            {
                // Nothing but the prompt - nothing to interrupt.
                return false;
            }

            this.SendInterrupt();

            // Give the console event a chance to be honoured before forcing the issue.
            for (int attempt = 0; attempt < 4; attempt++)
            {
                if (GetDescendantProcessIds(shellId).Count == 0) { return true; }
                Thread.Sleep(150);
            }

            List<int> survivors = GetDescendantProcessIds(shellId);
            for (int i = 0; i < survivors.Count; i++)
            {
                try
                {
                    Process child = Process.GetProcessById(survivors[i]);
                    child.Kill();
                    child.Close();
                }
                catch (ArgumentException) { }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { }
                catch (NotSupportedException) { }
            }
            return true;
        }

        /// <summary>
        /// Raises Ctrl+C on the hosted shell's console, interrupting whatever command is
        /// running while leaving cmd.exe itself alive. Does nothing if the shell is gone
        /// or this process cannot attach to its console.
        /// </summary>
        public void SendInterrupt()
        {
            Process process;
            lock (this.syncObject)
            {
                process = this.shellProcess;
            }
            if (process == null) { return; }
            try
            {
                if (process.HasExited) { return; }
            }
            catch (InvalidOperationException) { return; }

            if (!AttachConsole((uint)process.Id)) { return; }
            try
            {
                SetConsoleCtrlHandler(null, true);
                GenerateConsoleCtrlEvent(CTRL_C_EVENT, 0);
                // Give the console a moment to deliver the event before detaching.
                Thread.Sleep(50);
            }
            finally
            {
                FreeConsole();
                SetConsoleCtrlHandler(null, false);
            }
        }

        #endregion

        /// <summary>
        /// This method is called when shell has exited and it should be restarted
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        void ProcessExited(object sender, EventArgs e)
        {
            lock (this.syncObject)
            {
                this.shellProcess.Close();
                this.InitializeShellProcess(this.shellUI, null);
            }
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="currentLine"></param>
        /// <returns></returns>
        /// <remarks>This way depends on the shell prompt being set as default.</remarks>
        public string GetCurrentWorkingDirectory(string currentLine)
        {
            // Must never throw: this runs on the UI thread from the Tab-completion path,
            // where an exception surfaces as an unhandled WinForms dialog inside Visual
            // Studio. The line is only a *guess* at the prompt - it is whatever was last
            // appended, which is not a prompt at all while a command is still streaming
            // output ("Reply from ..."), right after cls, or with a custom PROMPT that has
            // no '>'. In those cases fall back to the last directory that did parse.
            if (currentLine != null)
            {
                int promptEnd = currentLine.IndexOf('>');
                if (promptEnd > 0)
                {
                    string candidate = currentLine.Substring(0, promptEnd);
                    try
                    {
                        if (Directory.Exists(candidate))
                        {
                            this.lastKnownDirectory = candidate;
                            return candidate;
                        }
                    }
                    catch (ArgumentException) { }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
            return this.lastKnownDirectory;
        }

        #endregion

        #region IDisposable Members

        public void Dispose()
        {
            this.Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (shellProcess != null && !shellProcess.HasExited)
            {
                shellProcess.EnableRaisingEvents = false;
                shellProcess.Kill();
            }
            if (this.commandBatchPath != null)
            {
                try { File.Delete(this.commandBatchPath); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                this.commandBatchPath = null;
            }
        }

        #endregion

        #region Methods - Output, Error Stream Handling

        private void ErrorBeginRead()
        {
            this.shellProcess.StandardError.BaseStream.BeginRead(errorBuffer, 0, errorBuffer.Length, new AsyncCallback(this.OnErrorInput), this.shellProcess);
        }

        private void OutputBeginRead()
        {
            this.shellProcess.StandardOutput.BaseStream.BeginRead(outputBuffer, 0, outputBuffer.Length, new AsyncCallback(this.OnOutputInput), this.shellProcess);
        }

        private void OnErrorInput(IAsyncResult result)
        {
            while (!Monitor.TryEnter(this.syncObject, 500)) { }
            try
            {
                if (result.AsyncState != this.shellProcess) return;
                // Dump the characters to the text box
                int cb = this.shellProcess.StandardError.BaseStream.EndRead(result);
                if (cb > 0)
                {
                    // Passed through verbatim, carriage returns included: the UI turns a
                    // bare CR into "rewrite the current line", which is how progress bars
                    // (git, pip, npm) are meant to render. Stripping it here used to stack
                    // every frame of the animation on top of each other.
                    string s = DecodeChunk(this.errorDecoder, errorBuffer, cb);

                    // Write, not WriteLine: this is a raw chunk of a byte stream, not a
                    // line. Reads end wherever the 1024-byte buffer fills, so appending a
                    // newline here chopped every stderr message longer than one buffer
                    // into ragged lines.
                    this.shellUI.Write(s);

                    // Start another read
                    ErrorBeginRead();
                }
            }
            finally
            {
                Monitor.Exit(this.syncObject);
            }
        }

        private void OnOutputInput(IAsyncResult result)
        {
            while (!Monitor.TryEnter(this.syncObject, 500)) { }
            try
            {
                if (result.AsyncState != this.shellProcess) return;
                int cb = this.shellProcess.StandardOutput.BaseStream.EndRead(result);
                if (cb > 0)
                {
                    // Verbatim, carriage returns included - see OnErrorInput.
                    string s = DecodeChunk(this.outputDecoder, outputBuffer, cb);

                    // cmd echoes back every command it reads from the pipe. Strip that echo
                    // by prefix rather than comparing the whole read: a read ends wherever
                    // the buffer fills, so the echo often arrives glued to the first lines
                    // of real output, and an equality test would then show the command
                    // twice. Matters more now that a non-ASCII command goes out as a long
                    // "call <temp batch>" line the user should never see.
                    if (lastCommand != null)
                    {
                        if (s.StartsWith(lastCommand, StringComparison.Ordinal))
                        {
                            s = s.Substring(lastCommand.Length);
                        }
                        lastCommand = null;
                    }

                    if (s.Length > 0)
                    {
                        this.shellUI.Write(s);
                    }

                    // Start another read
                    OutputBeginRead();
                }
            }
            finally
            {
                Monitor.Exit(this.syncObject);
            }
        }

        /// <summary>
        /// Decodes a chunk of raw bytes through a stateful Decoder, so a multi-byte
        /// character split across two reads is finished on the next chunk rather than
        /// turned into a replacement character. For every encoding used here the char
        /// count never exceeds the byte count, so the buffer is generously sized.
        /// </summary>
        private static string DecodeChunk(Decoder decoder, byte[] bytes, int count)
        {
            char[] chars = new char[count + 4];
            int produced = decoder.GetChars(bytes, 0, count, chars, 0);
            return new string(chars, 0, produced);
        }
        #endregion
    }
}