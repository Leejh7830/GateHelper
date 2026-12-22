namespace GateHelper.LogValidator
{
    partial class LogValidatorSettingForm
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
            this.btnSave = new System.Windows.Forms.Button();
            this.btnCancel = new System.Windows.Forms.Button();
            this.txtEquipmentTypes = new System.Windows.Forms.TextBox();
            this.txtLineZones = new System.Windows.Forms.TextBox();
            this.txtFactoryPrefixes = new System.Windows.Forms.TextBox();
            this.SuspendLayout();
            // 
            // btnSave
            // 
            this.btnSave.Location = new System.Drawing.Point(345, 315);
            this.btnSave.Name = "btnSave";
            this.btnSave.Size = new System.Drawing.Size(64, 36);
            this.btnSave.TabIndex = 2;
            this.btnSave.Text = "Save";
            this.btnSave.UseVisualStyleBackColor = true;
            this.btnSave.Click += new System.EventHandler(this.btnSave_Click);
            // 
            // btnCancel
            // 
            this.btnCancel.Location = new System.Drawing.Point(417, 315);
            this.btnCancel.Name = "btnCancel";
            this.btnCancel.Size = new System.Drawing.Size(77, 36);
            this.btnCancel.TabIndex = 3;
            this.btnCancel.Text = "Cancel";
            this.btnCancel.UseVisualStyleBackColor = true;
            this.btnCancel.Click += new System.EventHandler(this.btnCancel_Click);
            // 
            // txtEquipmentTypes
            // 
            this.txtEquipmentTypes.Location = new System.Drawing.Point(264, 79);
            this.txtEquipmentTypes.Multiline = true;
            this.txtEquipmentTypes.Name = "txtEquipmentTypes";
            this.txtEquipmentTypes.Size = new System.Drawing.Size(123, 125);
            this.txtEquipmentTypes.TabIndex = 8;
            // 
            // txtLineZones
            // 
            this.txtLineZones.Location = new System.Drawing.Point(135, 79);
            this.txtLineZones.Multiline = true;
            this.txtLineZones.Name = "txtLineZones";
            this.txtLineZones.Size = new System.Drawing.Size(123, 125);
            this.txtLineZones.TabIndex = 9;
            // 
            // txtFactoryPrefixes
            // 
            this.txtFactoryPrefixes.Location = new System.Drawing.Point(6, 79);
            this.txtFactoryPrefixes.Multiline = true;
            this.txtFactoryPrefixes.Name = "txtFactoryPrefixes";
            this.txtFactoryPrefixes.Size = new System.Drawing.Size(123, 125);
            this.txtFactoryPrefixes.TabIndex = 10;
            // 
            // LogValidatorSettingForm
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 12F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(516, 373);
            this.Controls.Add(this.txtFactoryPrefixes);
            this.Controls.Add(this.txtLineZones);
            this.Controls.Add(this.txtEquipmentTypes);
            this.Controls.Add(this.btnCancel);
            this.Controls.Add(this.btnSave);
            this.Name = "LogValidatorSettingForm";
            this.Text = "LogValidatorSettingForm";
            this.Load += new System.EventHandler(this.LogValidatorSettingForm_Load);
            this.ResumeLayout(false);
            this.PerformLayout();

        }

        #endregion
        private System.Windows.Forms.Button btnSave;
        private System.Windows.Forms.Button btnCancel;
        private System.Windows.Forms.TextBox txtEquipmentTypes;
        private System.Windows.Forms.TextBox txtLineZones;
        private System.Windows.Forms.TextBox txtFactoryPrefixes;
    }
}