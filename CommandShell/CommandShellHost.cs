// Copyright (C) Microsoft Corporation. All rights reserved.

using System;
using System.Collections.Generic;
using System.Text;
using System.Diagnostics;
using Microsoft.Win32;
using System.Text.RegularExpressions;
using System.Threading;
using System.IO;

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

        private byte[] errorBuffer = new byte[1024];

        private byte[] outputBuffer = new byte[1024];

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

        public void ExecuteCommand(string command)
        {
            lastCommand = command;

            //Send the command in the console's own code page (see GetCmdEncoding).
            StreamWriter writer = new StreamWriter(this.InputStream.BaseStream, GetCmdEncoding());
            writer.WriteLine(command);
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

        public void InitializeShellProcess(IShellUI ui, string startingDirectory)
        {
            lock (this.syncObject)
            {
                this.shellUI = ui;

                //HACK: Polling from the registry to build the tools directory for the VSVars.bat command line init
                //If this is to work with Whidbey or 2002 we should make it agnostic and find a way to get this from
                //the app object in the DTE. 
                RegistryKey rk = Registry.LocalMachine.OpenSubKey("SOFTWARE\\Microsoft\\VisualStudio\\8.0");
                string installDir = (String)rk.GetValue("InstallDir");
                installDir = installDir.Substring(0, installDir.Length - 5);
                installDir = installDir + "\\tools\\";

                // Create cmd.exe, turning off the window and redirecting I/O to us
                ProcessStartInfo info = new ProcessStartInfo("cmd.exe");

                //TODO: make this just the default option for an arguements option
                string argument = "/k \"\"" + installDir + "vsvars32.bat\"";
                if (!string.IsNullOrEmpty(startingDirectory) && System.IO.Directory.Exists(startingDirectory))
                {
                    argument += " & pushd \"" + startingDirectory + "\"";
                }
                // Consume the stray UTF-8 BOM that .NET flushes onto cmd.exe's stdin at
                // Process.Start: this in-line "set /p" silently reads that first line (the
                // primer below completes it with a newline), so the BOM never corrupts the
                // user's first real command - and, unlike a separate primer command, it
                // produces no extra prompt.
                argument += " & set /p _grdjunk=\"";
                info.Arguments = argument;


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
            if (currentLine == null)
            {
                throw new ArgumentNullException("currentLine");
            }
            currentLine = currentLine.Substring(0, currentLine.IndexOf(@">"));
            return currentLine;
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
                    string s = DecodeChunk(this.errorDecoder, errorBuffer, cb);

                    // prepare for ipconfig.exe and so on.
                    s = s.Replace("\r\n", "\n");
                    s = s.Replace("\r", "");
                    s = s.Replace("\n", "\r\n");

                    this.shellUI.WriteLine(s);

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
                    string s = DecodeChunk(this.outputDecoder, outputBuffer, cb);

                    // prepare for ipconfig.exe and so on.
                    s = s.Replace("\r\n", "\n");
                    s = s.Replace("\r", "");
                    s = s.Replace("\n", "\r\n");

                    if (lastCommand != null)
                    {
                        lastCommand += "\r\n";
                    }

                    if (!s.Equals(lastCommand))
                    {
                        this.shellUI.Write(s);
                        lastCommand = null;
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