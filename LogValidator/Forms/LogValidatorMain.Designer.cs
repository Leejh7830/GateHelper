namespace GateHelper.LogValidator
{
    partial class LogValidatorMain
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
            this.btnOpenValidator = new System.Windows.Forms.Button();
            this.btnOpenEditor = new System.Windows.Forms.Button();
            this.btnSettings = new System.Windows.Forms.Button();
            this.btnClose = new System.Windows.Forms.Button();
            this.btnIndex = new System.Windows.Forms.Button();
            this.SuspendLayout();
            // 
            // btnOpenValidator
            // 
            this.btnOpenValidator.Location = new System.Drawing.Point(32, 83);
            this.btnOpenValidator.Margin = new System.Windows.Forms.Padding(4, 6, 4, 6);
            this.btnOpenValidator.Name = "btnOpenValidator";
            this.btnOpenValidator.Size = new System.Drawing.Size(119, 43);
            this.btnOpenValidator.TabIndex = 107;
            this.btnOpenValidator.Text = "Validator";
            this.btnOpenValidator.UseVisualStyleBackColor = true;
            this.btnOpenValidator.Click += new System.EventHandler(this.btnOpenValidator_Click);
            // 
            // btnOpenEditor
            // 
            this.btnOpenEditor.Location = new System.Drawing.Point(32, 138);
            this.btnOpenEditor.Margin = new System.Windows.Forms.Padding(4, 6, 4, 6);
            this.btnOpenEditor.Name = "btnOpenEditor";
            this.btnOpenEditor.Size = new System.Drawing.Size(119, 43);
            this.btnOpenEditor.TabIndex = 108;
            this.btnOpenEditor.Text = "Scenario";
            this.btnOpenEditor.UseVisualStyleBackColor = true;
            this.btnOpenEditor.Click += new System.EventHandler(this.btnOpenEditor_Click);
            // 
            // btnSettings
            // 
            this.btnSettings.Location = new System.Drawing.Point(32, 285);
            this.btnSettings.Margin = new System.Windows.Forms.Padding(4, 6, 4, 6);
            this.btnSettings.Name = "btnSettings";
            this.btnSettings.Size = new System.Drawing.Size(119, 43);
            this.btnSettings.TabIndex = 100;
            this.btnSettings.Text = "Settings";
            this.btnSettings.UseVisualStyleBackColor = true;
            this.btnSettings.Click += new System.EventHandler(this.btnSettings_Click);
            // 
            // btnClose
            // 
            this.btnClose.Location = new System.Drawing.Point(32, 340);
            this.btnClose.Margin = new System.Windows.Forms.Padding(4, 6, 4, 6);
            this.btnClose.Name = "btnClose";
            this.btnClose.Size = new System.Drawing.Size(120, 36);
            this.btnClose.TabIndex = 101;
            this.btnClose.Text = "✕   Close";
            this.btnClose.UseVisualStyleBackColor = true;
            this.btnClose.Click += new System.EventHandler(this.btnClose_Click);
            // 
            // btnIndex
            // 
            this.btnIndex.Location = new System.Drawing.Point(6, 67);
            this.btnIndex.Name = "btnIndex";
            this.btnIndex.Size = new System.Drawing.Size(1, 1);
            this.btnIndex.TabIndex = 1;
            this.btnIndex.UseVisualStyleBackColor = true;
            // 
            // LogValidatorMain
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 12F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(384, 415);
            this.Controls.Add(this.btnIndex);
            this.Controls.Add(this.btnClose);
            this.Controls.Add(this.btnSettings);
            this.Controls.Add(this.btnOpenEditor);
            this.Controls.Add(this.btnOpenValidator);
            this.Name = "LogValidatorMain";
            this.Sizable = false;
            this.Text = "Log Validator Main";
            this.ResumeLayout(false);

        }

        #endregion

        private System.Windows.Forms.Button btnOpenValidator;
        private System.Windows.Forms.Button btnOpenEditor;
        private System.Windows.Forms.Button btnSettings;
        private System.Windows.Forms.Button btnClose;
        private System.Windows.Forms.Button btnIndex;
    }
}