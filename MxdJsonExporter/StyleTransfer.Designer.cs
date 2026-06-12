namespace MxdJsonExporter
{
    partial class StyleTransfer
    {
        /// <summary> 
        /// 必需的设计器变量。
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary> 
        /// 清理所有正在使用的资源。
        /// </summary>
        /// <param name="disposing">如果应释放托管资源，为 true；否则为 false。</param>
        //protected override void Dispose(bool disposing)
        //{
        //    if (disposing && (components != null))
        //    {
        //        components.Dispose();
        //    }
        //    base.Dispose(disposing);
        //}

        #region 组件设计器生成的代码

        /// <summary> 
        /// 设计器支持所需的方法 - 不要修改
        /// 使用代码编辑器修改此方法的内容。
        /// </summary>
        private void InitializeComponent()
        {
            this.MiddlePanel = new System.Windows.Forms.FlowLayoutPanel();
            this.TitleLabel = new System.Windows.Forms.Label();
            this.SearchBox = new System.Windows.Forms.TextBox();
            this.NavPanel = new System.Windows.Forms.TableLayoutPanel();
            this.TotalColor = new System.Windows.Forms.LinkLabel();
            this.WarmColor = new System.Windows.Forms.LinkLabel();
            this.ColdColor = new System.Windows.Forms.LinkLabel();
            this.MixedColor = new System.Windows.Forms.LinkLabel();
            this.MiddleColor = new System.Windows.Forms.LinkLabel();
            this.tableLayoutPanel1 = new System.Windows.Forms.TableLayoutPanel();
            this.PreviousPage = new System.Windows.Forms.LinkLabel();
            this.NextPage = new System.Windows.Forms.LinkLabel();
            this.pageLabel = new System.Windows.Forms.Label();
            this.NavPanel.SuspendLayout();
            this.tableLayoutPanel1.SuspendLayout();
            this.SuspendLayout();
            // 
            // MiddlePanel
            // 
            this.MiddlePanel.AutoScroll = true;
            this.MiddlePanel.BackColor = System.Drawing.SystemColors.ButtonHighlight;
            this.MiddlePanel.Dock = System.Windows.Forms.DockStyle.Fill;
            this.MiddlePanel.Location = new System.Drawing.Point(0, 213);
            this.MiddlePanel.Margin = new System.Windows.Forms.Padding(3, 0, 3, 3);
            this.MiddlePanel.Name = "MiddlePanel";
            this.MiddlePanel.Padding = new System.Windows.Forms.Padding(10);
            this.MiddlePanel.Size = new System.Drawing.Size(625, 943);
            this.MiddlePanel.TabIndex = 0;
            this.MiddlePanel.Paint += new System.Windows.Forms.PaintEventHandler(this.MiddlePanel_Paint);
            // 
            // TitleLabel
            // 
            this.TitleLabel.AutoSize = true;
            this.NavPanel.SetColumnSpan(this.TitleLabel, 4);
            this.TitleLabel.Font = new System.Drawing.Font("Segoe UI", 9F);
            this.TitleLabel.Location = new System.Drawing.Point(10, 20);
            this.TitleLabel.Margin = new System.Windows.Forms.Padding(10, 20, 3, 5);
            this.TitleLabel.Name = "TitleLabel";
            this.TitleLabel.Size = new System.Drawing.Size(89, 20);
            this.TitleLabel.TabIndex = 0;
            this.TitleLabel.Text = "图片样本库";
            // 
            // SearchBox
            // 
            this.NavPanel.SetColumnSpan(this.SearchBox, 4);
            this.SearchBox.Dock = System.Windows.Forms.DockStyle.Fill;
            this.SearchBox.Font = new System.Drawing.Font("宋体", 15F);
            this.SearchBox.Location = new System.Drawing.Point(10, 61);
            this.SearchBox.Margin = new System.Windows.Forms.Padding(10, 8, 10, 5);
            this.SearchBox.Name = "SearchBox";
            this.SearchBox.Size = new System.Drawing.Size(605, 36);
            this.SearchBox.TabIndex = 1;
            this.SearchBox.TextChanged += new System.EventHandler(this.SearchBox_TextChanged);
            this.SearchBox.KeyDown += new System.Windows.Forms.KeyEventHandler(this.SearchBox_KeyDown);
            // 
            // NavPanel
            // 
            this.NavPanel.BackColor = System.Drawing.SystemColors.ButtonHighlight;
            this.NavPanel.ColumnCount = 4;
            this.NavPanel.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 25F));
            this.NavPanel.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 25F));
            this.NavPanel.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 25F));
            this.NavPanel.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 25F));
            this.NavPanel.Controls.Add(this.TitleLabel, 0, 0);
            this.NavPanel.Controls.Add(this.SearchBox, 2, 0);
            this.NavPanel.Controls.Add(this.TotalColor, 0, 2);
            this.NavPanel.Controls.Add(this.WarmColor, 1, 2);
            this.NavPanel.Controls.Add(this.ColdColor, 2, 2);
            this.NavPanel.Controls.Add(this.MixedColor, 3, 2);
            this.NavPanel.Controls.Add(this.MiddleColor, 0, 3);
            this.NavPanel.Dock = System.Windows.Forms.DockStyle.Top;
            this.NavPanel.Location = new System.Drawing.Point(0, 0);
            this.NavPanel.Name = "NavPanel";
            this.NavPanel.RowCount = 4;
            this.NavPanel.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 25F));
            this.NavPanel.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 25F));
            this.NavPanel.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 25F));
            this.NavPanel.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 25F));
            this.NavPanel.Size = new System.Drawing.Size(625, 213);
            this.NavPanel.TabIndex = 2;
            // 
            // TotalColor
            // 
            this.TotalColor.AutoSize = true;
            this.TotalColor.Font = new System.Drawing.Font("Segoe UI", 9F);
            this.TotalColor.Location = new System.Drawing.Point(30, 116);
            this.TotalColor.Margin = new System.Windows.Forms.Padding(30, 10, 3, 10);
            this.TotalColor.Name = "TotalColor";
            this.TotalColor.Size = new System.Drawing.Size(41, 20);
            this.TotalColor.TabIndex = 2;
            this.TotalColor.TabStop = true;
            this.TotalColor.Text = "全部";
            this.TotalColor.LinkClicked += new System.Windows.Forms.LinkLabelLinkClickedEventHandler(this.TotalColor_LinkClicked);
            // 
            // WarmColor
            // 
            this.WarmColor.AutoSize = true;
            this.WarmColor.Font = new System.Drawing.Font("Segoe UI", 9F);
            this.WarmColor.Location = new System.Drawing.Point(186, 116);
            this.WarmColor.Margin = new System.Windows.Forms.Padding(30, 10, 3, 10);
            this.WarmColor.Name = "WarmColor";
            this.WarmColor.Size = new System.Drawing.Size(57, 20);
            this.WarmColor.TabIndex = 3;
            this.WarmColor.TabStop = true;
            this.WarmColor.Text = "暖色系";
            this.WarmColor.LinkClicked += new System.Windows.Forms.LinkLabelLinkClickedEventHandler(this.WarmColor_LinkClicked);
            // 
            // ColdColor
            // 
            this.ColdColor.AutoSize = true;
            this.ColdColor.Font = new System.Drawing.Font("Segoe UI", 9F);
            this.ColdColor.Location = new System.Drawing.Point(342, 116);
            this.ColdColor.Margin = new System.Windows.Forms.Padding(30, 10, 3, 10);
            this.ColdColor.Name = "ColdColor";
            this.ColdColor.Size = new System.Drawing.Size(57, 20);
            this.ColdColor.TabIndex = 4;
            this.ColdColor.TabStop = true;
            this.ColdColor.Text = "冷色系";
            this.ColdColor.LinkClicked += new System.Windows.Forms.LinkLabelLinkClickedEventHandler(this.ColdColor_LinkClicked);
            // 
            // MixedColor
            // 
            this.MixedColor.AutoSize = true;
            this.MixedColor.Font = new System.Drawing.Font("Segoe UI", 9F);
            this.MixedColor.Location = new System.Drawing.Point(498, 116);
            this.MixedColor.Margin = new System.Windows.Forms.Padding(30, 10, 3, 10);
            this.MixedColor.Name = "MixedColor";
            this.MixedColor.Size = new System.Drawing.Size(73, 20);
            this.MixedColor.TabIndex = 5;
            this.MixedColor.TabStop = true;
            this.MixedColor.Text = "混合色系";
            this.MixedColor.LinkClicked += new System.Windows.Forms.LinkLabelLinkClickedEventHandler(this.MixedColor_LinkClicked);
            // 
            // MiddleColor
            // 
            this.MiddleColor.AutoSize = true;
            this.MiddleColor.Font = new System.Drawing.Font("Segoe UI", 9F);
            this.MiddleColor.Location = new System.Drawing.Point(30, 169);
            this.MiddleColor.Margin = new System.Windows.Forms.Padding(30, 10, 3, 10);
            this.MiddleColor.Name = "MiddleColor";
            this.MiddleColor.Size = new System.Drawing.Size(73, 20);
            this.MiddleColor.TabIndex = 6;
            this.MiddleColor.TabStop = true;
            this.MiddleColor.Text = "中性色系";
            this.MiddleColor.LinkClicked += new System.Windows.Forms.LinkLabelLinkClickedEventHandler(this.MiddleColor_LinkClicked);
            // 
            // tableLayoutPanel1
            // 
            this.tableLayoutPanel1.BackColor = System.Drawing.SystemColors.ButtonHighlight;
            this.tableLayoutPanel1.ColumnCount = 3;
            this.tableLayoutPanel1.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 35F));
            this.tableLayoutPanel1.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 30F));
            this.tableLayoutPanel1.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 35F));
            this.tableLayoutPanel1.Controls.Add(this.PreviousPage, 0, 0);
            this.tableLayoutPanel1.Controls.Add(this.NextPage, 2, 0);
            this.tableLayoutPanel1.Controls.Add(this.pageLabel, 1, 0);
            this.tableLayoutPanel1.Dock = System.Windows.Forms.DockStyle.Bottom;
            this.tableLayoutPanel1.Location = new System.Drawing.Point(0, 1045);
            this.tableLayoutPanel1.Name = "tableLayoutPanel1";
            this.tableLayoutPanel1.RowCount = 1;
            this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.tableLayoutPanel1.Size = new System.Drawing.Size(625, 111);
            this.tableLayoutPanel1.TabIndex = 0;
            // 
            // PreviousPage
            // 
            this.PreviousPage.Anchor = System.Windows.Forms.AnchorStyles.None;
            this.PreviousPage.AutoSize = true;
            this.PreviousPage.Font = new System.Drawing.Font("Segoe UI", 9F);
            this.PreviousPage.Location = new System.Drawing.Point(104, 55);
            this.PreviousPage.Margin = new System.Windows.Forms.Padding(50, 30, 3, 10);
            this.PreviousPage.Name = "PreviousPage";
            this.PreviousPage.Size = new System.Drawing.Size(57, 20);
            this.PreviousPage.TabIndex = 7;
            this.PreviousPage.TabStop = true;
            this.PreviousPage.Text = "上一页";
            this.PreviousPage.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this.PreviousPage.LinkClicked += new System.Windows.Forms.LinkLabelLinkClickedEventHandler(this.PreviousPage_LinkClicked);
            // 
            // NextPage
            // 
            this.NextPage.Anchor = System.Windows.Forms.AnchorStyles.None;
            this.NextPage.AutoSize = true;
            this.NextPage.Font = new System.Drawing.Font("Segoe UI", 9F);
            this.NextPage.Location = new System.Drawing.Point(464, 55);
            this.NextPage.Margin = new System.Windows.Forms.Padding(5, 30, 50, 10);
            this.NextPage.Name = "NextPage";
            this.NextPage.Size = new System.Drawing.Size(57, 20);
            this.NextPage.TabIndex = 8;
            this.NextPage.TabStop = true;
            this.NextPage.Text = "下一页";
            this.NextPage.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this.NextPage.LinkClicked += new System.Windows.Forms.LinkLabelLinkClickedEventHandler(this.NextPage_LinkClicked);
            // 
            // pageLabel
            // 
            this.pageLabel.Anchor = System.Windows.Forms.AnchorStyles.None;
            this.pageLabel.AutoSize = true;
            this.pageLabel.Location = new System.Drawing.Point(309, 58);
            this.pageLabel.Margin = new System.Windows.Forms.Padding(5, 30, 10, 10);
            this.pageLabel.Name = "pageLabel";
            this.pageLabel.Size = new System.Drawing.Size(0, 15);
            this.pageLabel.TabIndex = 9;
            this.pageLabel.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            // 
            // StyleTransfer
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(8F, 15F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.Controls.Add(this.tableLayoutPanel1);
            this.Controls.Add(this.MiddlePanel);
            this.Controls.Add(this.NavPanel);
            this.Name = "StyleTransfer";
            this.Size = new System.Drawing.Size(625, 1156);
            this.NavPanel.ResumeLayout(false);
            this.NavPanel.PerformLayout();
            this.tableLayoutPanel1.ResumeLayout(false);
            this.tableLayoutPanel1.PerformLayout();
            this.ResumeLayout(false);

        }

        #endregion
        private System.Windows.Forms.FlowLayoutPanel MiddlePanel;
        private System.Windows.Forms.Label TitleLabel;
        private System.Windows.Forms.TextBox SearchBox;
        private System.Windows.Forms.TableLayoutPanel NavPanel;
        private System.Windows.Forms.LinkLabel TotalColor;
        private System.Windows.Forms.LinkLabel WarmColor;
        private System.Windows.Forms.LinkLabel ColdColor;
        private System.Windows.Forms.LinkLabel MixedColor;
        private System.Windows.Forms.LinkLabel MiddleColor;
        private System.Windows.Forms.TableLayoutPanel tableLayoutPanel1;
        private System.Windows.Forms.LinkLabel PreviousPage;
        private System.Windows.Forms.LinkLabel NextPage;
        private System.Windows.Forms.Label pageLabel;
    }
}
