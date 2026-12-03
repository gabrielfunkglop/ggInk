using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace gInk
{
	public partial class FormAbout : Form
	{
		public FormAbout()
		{
			InitializeComponent();
			Theme.Apply(this);
		}

		private void FormAbout_Load(object sender, EventArgs e)
		{
			this.Icon = gInk.Properties.Resources.icon_red;
			string version = Application.ProductVersion.Substring(0, Application.ProductVersion.Length-2)+"    built on " +Build.Timestamp;
#if ppInkSmall
            string built="Simplified";
#else
            string built = "Full";
#endif


            string about = Theme.AppName + " " + built + " v" + version + "\r\n";
            about += "https://github.com/gabrielfunkglop/ggInk\r\n";
            about += "\r\n";
            about += "Based on ppInk, changes (c) 2020-2024 Pubpub-ZZ\r\n";
            about += "https://github.com/pubpub-zz/ppInk\r\n";
            about += "Forked from gInk   (c) 2016-2020 Weizhi Nai\r\n";
            about += "Licensed under MIT\r\n";
			about += "\r\n";
			about += "Credits:\r\n";
			about += "Toolbar icons: Segoe Fluent Icons (Microsoft). Some earlier icons by Freepik.com.\r\n";

			this.Text = "About " + Theme.AppName;
			PictureBox logo = new PictureBox();
			logo.Image = FormCollection.getImgFromDiskOrRes("FloatingCall");
			logo.SizeMode = PictureBoxSizeMode.Zoom;
			logo.SetBounds(0, 12, ClientSize.Width, 84);
			logo.BackColor = Theme.Bg;
			Controls.Add(logo);
			textBox1.BackColor = Theme.Bg;
			textBox1.Font = new Font("Segoe UI", 9.5F);
			textBox1.SetBounds(16, logo.Bottom + 10, ClientSize.Width - 32, 215);
			ClientSize = new Size(ClientSize.Width + 60, textBox1.Bottom + 16);
			textBox1.Width = ClientSize.Width - 32;
			logo.Width = ClientSize.Width;
			textBox1.Text = about;
			textBox1.Select(textBox1.Text.Length, 0);
		}
	}
}
