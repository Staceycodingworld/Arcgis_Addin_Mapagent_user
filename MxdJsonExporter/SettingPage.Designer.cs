namespace MxdJsonExporter
{
    partial class SettingPage
    {
        /// <summary> 
        /// 必需的设计器变量。
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary> 
        /// 清理所有正在使用的资源。
        /// </summary>
        /// <param name="disposing">如果应释放托管资源，为 true；否则为 false。</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region 组件设计器生成的代码

        /// <summary> 
        /// 设计器支持所需的方法 - 不要修改
        /// 使用代码编辑器修改此方法的内容。
        /// </summary>
        private void InitializeComponent()
        {
            this.tableLayoutPanel1 = new System.Windows.Forms.TableLayoutPanel();
            this.setting = new System.Windows.Forms.Label();
            this.llm_setting = new System.Windows.Forms.Label();
            this.curllm_setting = new System.Windows.Forms.Label();
            this.api_setting = new System.Windows.Forms.Label();
            this.api_key = new System.Windows.Forms.Label();
            this.textBox1 = new System.Windows.Forms.TextBox();
            this.background = new System.Windows.Forms.CheckBox();
            this.default_button = new System.Windows.Forms.Button();
            this.llmModel_textBox = new System.Windows.Forms.TextBox();
            this.llmUrl_textBox = new System.Windows.Forms.TextBox();
            this.portSet_textBox = new System.Windows.Forms.TextBox();
            this.tableLayoutPanel1.SuspendLayout();
            this.SuspendLayout();
            // 
            // tableLayoutPanel1
            // 
            this.tableLayoutPanel1.BackColor = System.Drawing.SystemColors.ButtonHighlight;
            this.tableLayoutPanel1.ColumnCount = 2;
            this.tableLayoutPanel1.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 45.05208F));
            this.tableLayoutPanel1.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 54.94792F));
            this.tableLayoutPanel1.Controls.Add(this.setting, 0, 0);
            this.tableLayoutPanel1.Controls.Add(this.llm_setting, 0, 1);
            this.tableLayoutPanel1.Controls.Add(this.curllm_setting, 0, 2);
            this.tableLayoutPanel1.Controls.Add(this.api_setting, 0, 3);
            this.tableLayoutPanel1.Controls.Add(this.api_key, 0, 4);
            this.tableLayoutPanel1.Controls.Add(this.textBox1, 1, 4);
            this.tableLayoutPanel1.Controls.Add(this.background, 0, 5);
            this.tableLayoutPanel1.Controls.Add(this.default_button, 0, 6);
            this.tableLayoutPanel1.Controls.Add(this.llmModel_textBox, 1, 2);
            this.tableLayoutPanel1.Controls.Add(this.llmUrl_textBox, 1, 3);
            this.tableLayoutPanel1.Controls.Add(this.portSet_textBox, 1, 1);
            this.tableLayoutPanel1.Dock = System.Windows.Forms.DockStyle.Fill;
            this.tableLayoutPanel1.Location = new System.Drawing.Point(0, 0);
            this.tableLayoutPanel1.Name = "tableLayoutPanel1";
            this.tableLayoutPanel1.RowCount = 7;
            this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 47F));
            this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 47F));
            this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 46F));
            this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 48F));
            this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 47F));
            this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 43F));
            this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 353F));
            this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 20F));
            this.tableLayoutPanel1.Size = new System.Drawing.Size(384, 626);
            this.tableLayoutPanel1.TabIndex = 0;
            // 
            // setting
            // 
            this.setting.AutoSize = true;
            this.setting.Location = new System.Drawing.Point(10, 10);
            this.setting.Margin = new System.Windows.Forms.Padding(10, 10, 3, 0);
            this.setting.Name = "setting";
            this.setting.Size = new System.Drawing.Size(29, 12);
            this.setting.TabIndex = 0;
            this.setting.Text = "设置";
            // 
            // llm_setting
            // 
            this.llm_setting.AutoSize = true;
            this.llm_setting.Location = new System.Drawing.Point(10, 57);
            this.llm_setting.Margin = new System.Windows.Forms.Padding(10, 10, 3, 0);
            this.llm_setting.Name = "llm_setting";
            this.llm_setting.Size = new System.Drawing.Size(53, 12);
            this.llm_setting.TabIndex = 1;
            this.llm_setting.Text = "端口设置";
            // 
            // curllm_setting
            // 
            this.curllm_setting.AutoSize = true;
            this.curllm_setting.Location = new System.Drawing.Point(10, 104);
            this.curllm_setting.Margin = new System.Windows.Forms.Padding(10, 10, 3, 0);
            this.curllm_setting.Name = "curllm_setting";
            this.curllm_setting.Size = new System.Drawing.Size(77, 12);
            this.curllm_setting.TabIndex = 2;
            this.curllm_setting.Text = "当前语言模型";
            // 
            // api_setting
            // 
            this.api_setting.AutoSize = true;
            this.api_setting.Location = new System.Drawing.Point(10, 150);
            this.api_setting.Margin = new System.Windows.Forms.Padding(10, 10, 3, 0);
            this.api_setting.Name = "api_setting";
            this.api_setting.Size = new System.Drawing.Size(71, 12);
            this.api_setting.TabIndex = 3;
            this.api_setting.Text = "API接口地址";
            // 
            // api_key
            // 
            this.api_key.AutoSize = true;
            this.api_key.Location = new System.Drawing.Point(10, 198);
            this.api_key.Margin = new System.Windows.Forms.Padding(10, 10, 3, 0);
            this.api_key.Name = "api_key";
            this.api_key.Size = new System.Drawing.Size(47, 12);
            this.api_key.TabIndex = 4;
            this.api_key.Text = "API密钥";
            // 
            // textBox1
            // 
            this.textBox1.Location = new System.Drawing.Point(182, 198);
            this.textBox1.Margin = new System.Windows.Forms.Padding(10, 10, 3, 0);
            this.textBox1.Name = "textBox1";
            this.textBox1.Size = new System.Drawing.Size(185, 21);
            this.textBox1.TabIndex = 7;
            this.textBox1.TextChanged += new System.EventHandler(this.textBox1_TextChanged);
            // 
            // background
            // 
            this.background.AutoSize = true;
            this.background.Location = new System.Drawing.Point(10, 245);
            this.background.Margin = new System.Windows.Forms.Padding(10, 10, 3, 0);
            this.background.Name = "background";
            this.background.Size = new System.Drawing.Size(96, 16);
            this.background.TabIndex = 8;
            this.background.Text = "是否需要底图";
            this.background.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this.background.UseVisualStyleBackColor = true;
            this.background.CheckedChanged += new System.EventHandler(this.background_CheckedChanged);
            // 
            // default_button
            // 
            this.default_button.Anchor = System.Windows.Forms.AnchorStyles.Top;
            this.tableLayoutPanel1.SetColumnSpan(this.default_button, 2);
            this.default_button.Location = new System.Drawing.Point(154, 288);
            this.default_button.Margin = new System.Windows.Forms.Padding(3, 10, 3, 3);
            this.default_button.Name = "default_button";
            this.default_button.Size = new System.Drawing.Size(75, 23);
            this.default_button.TabIndex = 9;
            this.default_button.Text = "重置默认";
            this.default_button.UseVisualStyleBackColor = true;
            this.default_button.Click += new System.EventHandler(this.default_button_Click);
            // 
            // llmModel_textBox
            // 
            this.llmModel_textBox.Location = new System.Drawing.Point(182, 104);
            this.llmModel_textBox.Margin = new System.Windows.Forms.Padding(10, 10, 3, 0);
            this.llmModel_textBox.Name = "llmModel_textBox";
            this.llmModel_textBox.Size = new System.Drawing.Size(185, 21);
            this.llmModel_textBox.TabIndex = 10;
            this.llmModel_textBox.TextChanged += new System.EventHandler(this.llmModel_textBox_TextChanged);
            // 
            // llmUrl_textBox
            // 
            this.llmUrl_textBox.Location = new System.Drawing.Point(182, 150);
            this.llmUrl_textBox.Margin = new System.Windows.Forms.Padding(10, 10, 3, 0);
            this.llmUrl_textBox.Name = "llmUrl_textBox";
            this.llmUrl_textBox.Size = new System.Drawing.Size(185, 21);
            this.llmUrl_textBox.TabIndex = 11;
            this.llmUrl_textBox.TextChanged += new System.EventHandler(this.llmUrl_textBox_TextChanged);
            // 
            // portSet_textBox
            // 
            this.portSet_textBox.Location = new System.Drawing.Point(182, 57);
            this.portSet_textBox.Margin = new System.Windows.Forms.Padding(10, 10, 3, 0);
            this.portSet_textBox.Name = "portSet_textBox";
            this.portSet_textBox.Size = new System.Drawing.Size(185, 21);
            this.portSet_textBox.TabIndex = 12;
            this.portSet_textBox.TextChanged += new System.EventHandler(this.portSet_textBox_TextChanged);
            // 
            // SettingPage
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 12F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.Controls.Add(this.tableLayoutPanel1);
            this.Name = "SettingPage";
            this.Size = new System.Drawing.Size(384, 626);
            this.tableLayoutPanel1.ResumeLayout(false);
            this.tableLayoutPanel1.PerformLayout();
            this.ResumeLayout(false);

        }

        #endregion

        private System.Windows.Forms.TableLayoutPanel tableLayoutPanel1;
        private System.Windows.Forms.Label setting;
        private System.Windows.Forms.Label llm_setting;
        private System.Windows.Forms.Label curllm_setting;
        private System.Windows.Forms.Label api_setting;
        private System.Windows.Forms.Label api_key;
        private System.Windows.Forms.TextBox textBox1;
        private System.Windows.Forms.CheckBox background;
        private System.Windows.Forms.Button default_button;
        private System.Windows.Forms.TextBox llmModel_textBox;
        private System.Windows.Forms.TextBox llmUrl_textBox;
        private System.Windows.Forms.TextBox portSet_textBox;
    }
}
