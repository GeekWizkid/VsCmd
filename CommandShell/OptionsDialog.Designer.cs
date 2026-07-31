namespace Microsoft.VSPowerToys.VSCmdShell
{
    partial class OptionsDialog
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            this.label1 = new System.Windows.Forms.Label();
            this.uxShellList = new System.Windows.Forms.ComboBox();
            this.groupBox1 = new System.Windows.Forms.GroupBox();
            this.uxBackColorChange = new System.Windows.Forms.Button();
            this.uxSample = new System.Windows.Forms.RichTextBox();
            this.uxColorChange = new System.Windows.Forms.Button();
            this.uxFontUseVS = new System.Windows.Forms.CheckBox();
            this.label2 = new System.Windows.Forms.Label();
            this.uxFontChange = new System.Windows.Forms.Button();
            this.uxFontDialog = new System.Windows.Forms.FontDialog();
            this.uxColorDialog = new System.Windows.Forms.ColorDialog();
            this.uxShellFileDialog = new System.Windows.Forms.OpenFileDialog();
            this.uxBackColorDialog = new System.Windows.Forms.ColorDialog();
            this.groupBox2 = new System.Windows.Forms.GroupBox();
            this.uxCustomDirectory = new System.Windows.Forms.TextBox();
            this.label3 = new System.Windows.Forms.Label();
            this.uxBrowseCustomDirectory = new System.Windows.Forms.Button();
            this.uxMoveDown = new System.Windows.Forms.Button();
            this.uxMoveUp = new System.Windows.Forms.Button();
            this.uxStartingPreferences = new System.Windows.Forms.ListBox();
            this.uxFolderDialog = new System.Windows.Forms.FolderBrowserDialog();
            this.label4 = new System.Windows.Forms.Label();
            this.groupBox1.SuspendLayout();
            this.groupBox2.SuspendLayout();
            this.SuspendLayout();
            // 
            // label1
            // 
            this.label1.AutoSize = true;
            this.label1.Location = new System.Drawing.Point(3, 10);
            this.label1.Name = "label1";
            this.label1.Size = new System.Drawing.Size(80, 13);
            this.label1.TabIndex = 0;
            this.label1.Text = "Shell &Selection:";
            // 
            // uxShellList
            // 
            this.uxShellList.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
                        | System.Windows.Forms.AnchorStyles.Right)));
            this.uxShellList.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.uxShellList.FormattingEnabled = true;
            this.uxShellList.Location = new System.Drawing.Point(6, 27);
            this.uxShellList.Name = "uxShellList";
            this.uxShellList.Size = new System.Drawing.Size(372, 21);
            this.uxShellList.TabIndex = 1;
            this.uxShellList.SelectedIndexChanged += new System.EventHandler(this.uxShellList_SelectedIndexChanged);
            // 
            // groupBox1
            // 
            this.groupBox1.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
                        | System.Windows.Forms.AnchorStyles.Right)));
            this.groupBox1.Controls.Add(this.uxBackColorChange);
            this.groupBox1.Controls.Add(this.uxSample);
            this.groupBox1.Controls.Add(this.uxColorChange);
            this.groupBox1.Controls.Add(this.uxFontUseVS);
            this.groupBox1.Controls.Add(this.label2);
            this.groupBox1.Controls.Add(this.uxFontChange);
            this.groupBox1.Location = new System.Drawing.Point(6, 54);
            this.groupBox1.Name = "groupBox1";
            this.groupBox1.Size = new System.Drawing.Size(372, 107);
            this.groupBox1.TabIndex = 2;
            this.groupBox1.TabStop = false;
            this.groupBox1.Text = "Console Font";
            // 
            // uxBackColorChange
            // 
            this.uxBackColorChange.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
            this.uxBackColorChange.Location = new System.Drawing.Point(248, 75);
            this.uxBackColorChange.Name = "uxBackColorChange";
            this.uxBackColorChange.Size = new System.Drawing.Size(115, 23);
            this.uxBackColorChange.TabIndex = 6;
            this.uxBackColorChange.Text = "Change Background";
            this.uxBackColorChange.UseVisualStyleBackColor = true;
            this.uxBackColorChange.Click += new System.EventHandler(this.ShowFontBackColorChange);
            // 
            // uxSample
            // 
            this.uxSample.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom)
                        | System.Windows.Forms.AnchorStyles.Left)
                        | System.Windows.Forms.AnchorStyles.Right)));
            this.uxSample.Location = new System.Drawing.Point(78, 39);
            this.uxSample.Name = "uxSample";
            this.uxSample.Size = new System.Drawing.Size(285, 30);
            this.uxSample.TabIndex = 5;
            this.uxSample.TabStop = false;
            this.uxSample.Text = "Sample console text";
            // 
            // uxColorChange
            // 
            this.uxColorChange.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
            this.uxColorChange.Location = new System.Drawing.Point(128, 75);
            this.uxColorChange.Name = "uxColorChange";
            this.uxColorChange.Size = new System.Drawing.Size(114, 23);
            this.uxColorChange.TabIndex = 4;
            this.uxColorChange.Text = "Change Text &Color";
            this.uxColorChange.UseVisualStyleBackColor = true;
            this.uxColorChange.Click += new System.EventHandler(this.ShowFontColorChangeDialog);
            // 
            // uxFontUseVS
            // 
            this.uxFontUseVS.AutoSize = true;
            this.uxFontUseVS.Location = new System.Drawing.Point(6, 19);
            this.uxFontUseVS.Name = "uxFontUseVS";
            this.uxFontUseVS.Size = new System.Drawing.Size(257, 17);
            this.uxFontUseVS.TabIndex = 2;
            this.uxFontUseVS.Text = "Use &Visual Studio Settings for Command Window";
            this.uxFontUseVS.UseVisualStyleBackColor = true;
            this.uxFontUseVS.CheckedChanged += new System.EventHandler(this.uxFontUseVS_CheckedChanged);
            // 
            // label2
            // 
            this.label2.AutoSize = true;
            this.label2.Location = new System.Drawing.Point(3, 39);
            this.label2.Name = "label2";
            this.label2.Size = new System.Drawing.Size(69, 13);
            this.label2.TabIndex = 4;
            this.label2.Text = "Sample Font:";
            // 
            // uxFontChange
            // 
            this.uxFontChange.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
            this.uxFontChange.Location = new System.Drawing.Point(29, 75);
            this.uxFontChange.Name = "uxFontChange";
            this.uxFontChange.Size = new System.Drawing.Size(93, 23);
            this.uxFontChange.TabIndex = 3;
            this.uxFontChange.Text = "Change &Font";
            this.uxFontChange.UseVisualStyleBackColor = true;
            this.uxFontChange.Click += new System.EventHandler(this.ShowFontChangeDialog);
            // 
            // uxShellFileDialog
            // 
            this.uxShellFileDialog.Filter = ".Net Libraries|*.dll";
            // 
            // groupBox2
            // 
            this.groupBox2.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom)
                        | System.Windows.Forms.AnchorStyles.Left)
                        | System.Windows.Forms.AnchorStyles.Right)));
            this.groupBox2.Controls.Add(this.label4);
            this.groupBox2.Controls.Add(this.uxCustomDirectory);
            this.groupBox2.Controls.Add(this.label3);
            this.groupBox2.Controls.Add(this.uxBrowseCustomDirectory);
            this.groupBox2.Controls.Add(this.uxMoveDown);
            this.groupBox2.Controls.Add(this.uxMoveUp);
            this.groupBox2.Controls.Add(this.uxStartingPreferences);
            this.groupBox2.Location = new System.Drawing.Point(6, 167);
            this.groupBox2.Name = "groupBox2";
            this.groupBox2.Size = new System.Drawing.Size(372, 122);
            this.groupBox2.TabIndex = 3;
            this.groupBox2.TabStop = false;
            this.groupBox2.Text = "Starting Directory";
            // 
            // uxCustomDirectory
            // 
            this.uxCustomDirectory.Location = new System.Drawing.Point(90, 95);
            this.uxCustomDirectory.Name = "uxCustomDirectory";
            this.uxCustomDirectory.ReadOnly = true;
            this.uxCustomDirectory.Size = new System.Drawing.Size(173, 20);
            this.uxCustomDirectory.TabIndex = 5;
            // 
            // label3
            // 
            this.label3.AutoSize = true;
            this.label3.Location = new System.Drawing.Point(7, 98);
            this.label3.Name = "label3";
            this.label3.Size = new System.Drawing.Size(77, 13);
            this.label3.TabIndex = 4;
            this.label3.Text = "User Directory:";
            // 
            // uxBrowseCustomDirectory
            // 
            this.uxBrowseCustomDirectory.Location = new System.Drawing.Point(269, 95);
            this.uxBrowseCustomDirectory.Name = "uxBrowseCustomDirectory";
            this.uxBrowseCustomDirectory.Size = new System.Drawing.Size(94, 20);
            this.uxBrowseCustomDirectory.TabIndex = 3;
            this.uxBrowseCustomDirectory.Text = "Browse...";
            this.uxBrowseCustomDirectory.UseVisualStyleBackColor = true;
            this.uxBrowseCustomDirectory.Click += new System.EventHandler(this.uxBrowseCustomDirectory_Click);
            // 
            // uxMoveDown
            // 
            this.uxMoveDown.Location = new System.Drawing.Point(270, 65);
            this.uxMoveDown.Name = "uxMoveDown";
            this.uxMoveDown.Size = new System.Drawing.Size(93, 23);
            this.uxMoveDown.TabIndex = 2;
            this.uxMoveDown.Text = "Down";
            this.uxMoveDown.UseVisualStyleBackColor = true;
            this.uxMoveDown.Click += new System.EventHandler(this.uxMoveDown_Click);
            // 
            // uxMoveUp
            // 
            this.uxMoveUp.Location = new System.Drawing.Point(270, 36);
            this.uxMoveUp.Name = "uxMoveUp";
            this.uxMoveUp.Size = new System.Drawing.Size(93, 23);
            this.uxMoveUp.TabIndex = 1;
            this.uxMoveUp.Text = "Up";
            this.uxMoveUp.UseVisualStyleBackColor = true;
            this.uxMoveUp.Click += new System.EventHandler(this.uxMoveUp_Click);
            // 
            // uxStartingPreferences
            // 
            this.uxStartingPreferences.FormattingEnabled = true;
            this.uxStartingPreferences.Location = new System.Drawing.Point(7, 36);
            this.uxStartingPreferences.Name = "uxStartingPreferences";
            this.uxStartingPreferences.Size = new System.Drawing.Size(256, 56);
            this.uxStartingPreferences.TabIndex = 0;
            // 
            // uxFolderDialog
            // 
            this.uxFolderDialog.Description = "Please select the folder you want shells to start in:";
            this.uxFolderDialog.ShowNewFolderButton = false;
            // 
            // label4
            // 
            this.label4.AutoSize = true;
            this.label4.Location = new System.Drawing.Point(7, 17);
            this.label4.Name = "label4";
            this.label4.Size = new System.Drawing.Size(264, 13);
            this.label4.TabIndex = 6;
            this.label4.Text = "Initial directory will be determined in the following order:";
            // 
            // OptionsDialog
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.AutoSize = true;
            this.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.Controls.Add(this.groupBox2);
            this.Controls.Add(this.groupBox1);
            this.Controls.Add(this.uxShellList);
            this.Controls.Add(this.label1);
            this.Name = "OptionsDialog";
            this.Size = new System.Drawing.Size(390, 320);
            this.Load += new System.EventHandler(this.OptionsDialog_Load);
            this.groupBox1.ResumeLayout(false);
            this.groupBox1.PerformLayout();
            this.groupBox2.ResumeLayout(false);
            this.groupBox2.PerformLayout();
            this.ResumeLayout(false);
            this.PerformLayout();

        }

        #endregion

        private System.Windows.Forms.Label label1;
        private System.Windows.Forms.ComboBox uxShellList;
        private System.Windows.Forms.GroupBox groupBox1;
        private System.Windows.Forms.Button uxFontChange;
        private System.Windows.Forms.FontDialog uxFontDialog;
        private System.Windows.Forms.CheckBox uxFontUseVS;
        private System.Windows.Forms.Button uxColorChange;
        private System.Windows.Forms.ColorDialog uxColorDialog;
        private System.Windows.Forms.RichTextBox uxSample;
        private System.Windows.Forms.Label label2;
        private System.Windows.Forms.OpenFileDialog uxShellFileDialog;
        private System.Windows.Forms.Button uxBackColorChange;
        private System.Windows.Forms.ColorDialog uxBackColorDialog;
        private System.Windows.Forms.GroupBox groupBox2;
        private System.Windows.Forms.ListBox uxStartingPreferences;
        private System.Windows.Forms.Button uxBrowseCustomDirectory;
        private System.Windows.Forms.Button uxMoveDown;
        private System.Windows.Forms.Button uxMoveUp;
        private System.Windows.Forms.TextBox uxCustomDirectory;
        private System.Windows.Forms.Label label3;
        private System.Windows.Forms.FolderBrowserDialog uxFolderDialog;
        private System.Windows.Forms.Label label4;

    }
}