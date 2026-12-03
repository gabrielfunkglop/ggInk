using System;
using System.Globalization;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Ink;

namespace gInk
{
    public partial class ArrowSelDlg : Form
    {
        Root Root;
        string ArrowHead;
        string ArrowTail;
        Stroke EditStroke=null;
        public ArrowSelDlg(Root r)
        {
            Root = r;
            InitializeComponent();
            Theme.Apply(this);
            // arrowheads are black pictures: keep their preview area light so they stay visible
            Color paper = Color.FromArgb(226, 226, 230);
            ArrowHead_Pnl.Parent.BackColor = paper;
            ArrowHead_Pnl.BackColor = paper;
            ArrowTail_Pnl.BackColor = paper;
            PrevBtn.Text = Root.Local.ButtonPrevText;
            NextBtn.Text = Root.Local.ButtonNextText;
            AddBtn.Text = Root.Local.ButtonAddText;
            DelBtn.Text = Root.Local.ButtonDelText;
            QuitBtn.Text = Root.Local.ButtonExitText;
            SaveBtn.Text = Root.Local.ButtonSaveText;
            Initialize();
        }

        public void Initialize(Stroke st=null)
        {
            ArrowHead_Pnl.BackgroundImage?.Dispose();
            ArrowTail_Pnl.BackgroundImage?.Dispose();
            if (st!=null)
            {
                EditStroke = st;
                ArrowHead = st.Info().ArrowStartFile;
                ArrowTail = st.Info().ArrowEndFile;
                PrevBtn.Visible = false;
                NextBtn.Visible = false;
                AddBtn.Visible = false;
                DelBtn.Visible = false;
                this.Text = Root.Local.ArrowDlg;
            }
            else
            {
                ArrowHead = Root.ArrowHead[Root.CurrentArrow];
                ArrowTail = Root.ArrowTail[Root.CurrentArrow];
                this.Text = Root.Local.ArrowDlg + string.Format(" - {0}/{1}", Root.CurrentArrow + 1, Root.ArrowHead.Count);
            }
            string[] strs = ArrowHead.Split('%');        
            ArrowHead_Pnl.BackgroundImage = (Image)FormCollection.getImgFromDiskOrRes(strs[0]).Clone();
            HeadScaleEd.Text = strs.Length > 1 ?strs[1]:"1.0";

            strs = ArrowTail.Split('%');
            ArrowTail_Pnl.BackgroundImage = (Image)FormCollection.getImgFromDiskOrRes(strs[0]).Clone();
            ArrowTail_Pnl.BackgroundImage.RotateFlip(RotateFlipType.Rotate180FlipNone);
            TailScaleEd.Text = strs.Length > 1 ? strs[1] : "1.0";
            SaveBtn.Enabled = false;
        }

        private void ArrowHead_Pnl_Click(object sender, EventArgs e)
        {
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.FileName = ArrowHead.Split('%')[0];
                dlg.InitialDirectory = Program.RunningFolder;
                dlg.Filter = "Images(*.png;*.bmp;*.jpg;*.jpeg;*.gif;*.ico;*.apng)|*.png;*.bmp;*.jpg;*.jpeg;*.gif;*.ico;*.apng|All files (*.*)|*.*";
                dlg.RestoreDirectory = true;
                dlg.FilterIndex = 1;
                DialogResult rst = dlg.ShowDialog();
                if (rst == DialogResult.OK)
                {
                    ArrowHead_Pnl.BackgroundImage.Dispose();
                    ArrowHead = dlg.FileName;
                    ArrowHead_Pnl.BackgroundImage = new Bitmap(ArrowHead);
                    if(float.Parse(HeadScaleEd.Text, CultureInfo.InvariantCulture) != 1.0F)
                    {
                        ArrowHead = ArrowHead + "%" + HeadScaleEd.Text;
                    }
                    SaveBtn.Enabled = true;
                }
            }
        }

        private void ArrowTail_Pnl_Click(object sender, EventArgs e)
        {
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.FileName = ArrowTail.Split('%')[0];
                dlg.InitialDirectory = Program.RunningFolder;
                dlg.Filter = "Images(*.png;*.bmp;*.jpg;*.jpeg;*.gif;*.ico;*.apng)|*.png;*.bmp;*.jpg;*.jpeg;*.gif;*.ico;*.apng|All files (*.*)|*.*";
                dlg.RestoreDirectory = true;
                dlg.FilterIndex = 1;
                DialogResult rst = dlg.ShowDialog();
                if (rst == DialogResult.OK)
                {
                    ArrowTail_Pnl.BackgroundImage.Dispose();
                    ArrowTail = dlg.FileName;
                    ArrowTail_Pnl.BackgroundImage = new Bitmap(ArrowTail);
                    ArrowTail_Pnl.BackgroundImage.RotateFlip(RotateFlipType.Rotate180FlipNone);
                    if (float.Parse(TailScaleEd.Text, CultureInfo.InvariantCulture) != 1.0F)
                    {
                        ArrowTail = ArrowTail + "%" + TailScaleEd.Text;
                    }
                    SaveBtn.Enabled = true;
                }
            }
        }

        private void SaveBtn_Click(object sender, EventArgs e)
        {
            if(EditStroke!=null)
            {
                double theta = Math.Atan2(EditStroke.Info().ArrowEndY - EditStroke.Info().ArrowStartY,
                                          EditStroke.Info().ArrowEndX - EditStroke.Info().ArrowStartX);
                int l1;
                Root.FormCollection.StoredArrowImages[EditStroke.Info().ArrowStartIndex].Dispose();
                Bitmap bmp = Root.FormCollection.PrepareArrowBitmap(ArrowHead, EditStroke.DrawingAttributes.Color, EditStroke.DrawingAttributes.Transparency,
                           Root.HiMetricToPixel(EditStroke.DrawingAttributes.Width), (float)theta, out l1);
                Root.FormCollection.StoredArrowImages[EditStroke.Info().ArrowStartIndex]=bmp;
                EditStroke.Info().ArrowStartFile = ArrowHead;

                Root.FormCollection.StoredArrowImages[EditStroke.Info().ArrowEndIndex].Dispose();
                bmp = Root.FormCollection.PrepareArrowBitmap(ArrowTail, EditStroke.DrawingAttributes.Color, EditStroke.DrawingAttributes.Transparency,
                           Root.HiMetricToPixel(EditStroke.DrawingAttributes.Width), (float)(Math.PI + theta), out l1);
                Root.FormCollection.StoredArrowImages[EditStroke.Info().ArrowEndIndex] = bmp;
                EditStroke.Info().ArrowEndFile = ArrowTail;

                Root.UponAllDrawingUpdate = true;
                DialogResult = DialogResult.Cancel;
                Close(); 
            }
            else
            {
                Root.ArrowHead[Root.CurrentArrow] = ArrowHead;
                Root.ArrowTail[Root.CurrentArrow] = ArrowTail;
            }
            SaveBtn.Enabled = false;
        }

        private void NextBtn_Click(object sender, EventArgs e)
        {
            if (++Root.CurrentArrow >= Root.ArrowHead.Count) Root.CurrentArrow = 0;
            Initialize();
        }

        private void PrevBtn_Click(object sender, EventArgs e)
        {
            if (--Root.CurrentArrow < 0) Root.CurrentArrow = Root.ArrowHead.Count-1;
            Initialize();
        }

        private void DelBtn_Click(object sender, EventArgs e)
        {
            if(Root.ArrowHead.Count>1)
            {
                Root.ArrowHead.RemoveAt(Root.CurrentArrow);
                Root.ArrowTail.RemoveAt(Root.CurrentArrow);
                if (Root.CurrentArrow >= Root.ArrowHead.Count)
                    Root.CurrentArrow = 0;
            }
            Initialize();
        }

        private void AddBtn_Click(object sender, EventArgs e)
        {
            Root.CurrentArrow++;
            Root.ArrowHead.Insert(Root.CurrentArrow, "Arw_None");
            Root.ArrowTail.Insert(Root.CurrentArrow, "Arw_None");
            Initialize();
        }

        private void QuitBtn_Click(object sender, EventArgs e)
        {
        }

        private void HeadScaleEd_Validated(object sender, EventArgs e)
        {
            ArrowHead = ArrowHead.Split('%')[0] + "%" + HeadScaleEd.Text;
            SaveBtn.Enabled = true;
        }

        private void TailScaleEd_Validated(object sender, EventArgs e)
        {
            ArrowTail = ArrowTail.Split('%')[0] + "%" + TailScaleEd.Text;
            SaveBtn.Enabled = true;
        }

        private void ScaleEd_Validating(object sender, CancelEventArgs e)
        {
            float f;
            TextBox tb = sender as TextBox;
            if (float.TryParse(tb.Text.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out f))
            {
                tb.BackColor = Theme.Input;
                if(e != null)e.Cancel = false;
                SaveBtn.Enabled = true;
            }
            else
            {
                tb.BackColor = Theme.Invalid;
                if (e != null) e.Cancel = true;
                SaveBtn.Enabled = false;
            }
        }

        private void ScaleEd_TextChanged(object sender, EventArgs e)
        {
            ScaleEd_Validating(sender, null);
        }

        private void TailScaleEd_Leave(object sender, EventArgs e)
        {
            float f;
            if(float.TryParse(TailScaleEd.Text.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out f) && f != 1.0)
                ArrowTail = ArrowTail.Split('%')[0] + "%" + TailScaleEd.Text;
        }

        private void HeadScaleEd_Leave(object sender, EventArgs e)
        {
            float f;
            if (float.TryParse(HeadScaleEd.Text.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out f) && f != 1.0)
                ArrowHead = ArrowHead.Split('%')[0] + "%" + HeadScaleEd.Text;
        }
    }
}
