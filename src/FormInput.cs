using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using Microsoft.Ink;

namespace gInk
{
    public partial class FormInput : Form
    {
        Microsoft.Ink.Stroke stroke;
        Root Root;
        string Saved_Txt;
        Font Saved_Font;
        DrawingAttributes Saved_Da;
        bool Saved_Frame;
        bool Saved_White;
        bool Saved_Black;


        public FormInput(string caption, string label, string txt, bool ML, gInk.Root rt = null, Microsoft.Ink.Stroke stk = null, bool invisible = false)
        {
            InitializeComponent();
            Theme.Apply(this);
            
            // local
            this.btOK.Text = rt.Local.ButtonOkText;
            this.btCancel.Text = rt.Local.ButtonCancelText;
            this.FontBtn.Text = rt.Local.ButtonFontText;
            this.ColorBtn.Text = rt.Local.OptionsPensColor;
            boxingCb.Items.AddRange(rt.Local.TextFramingText.Split(';'));

            Text = caption;
            captionLbl.Text = label;
            if (ML)
            {
                InputML.Visible = true;
                txt = txt.Replace("\r\n", "\n").Replace("\n", "\r\n"); //in order to get multiline text to be correctly editable after restore
                InputML.Text = txt;
                ActiveControl = InputML;
            }
            else
            {
                InputSL.Visible = true;
                InputSL.Text = txt;
                ActiveControl = InputSL;
            }
            Root = rt;
            stroke = stk;

            if (invisible)
            {
                if (rt.TextDlgHiddenOpacity < 1.0)
                    this.VisibleCb.Checked = true;
            }
            else
                this.VisibleCb.Visible = false;

            if (stroke == null)
            {
                FontBtn.Visible = false;
                boxingCb.Visible = false;
            }
            else
            {
                FontBtn.Visible = true;
                ColorBtn.Visible = true;
                boxingCb.Visible = true;// !stk.Info().IsTag;

                FontDlg.Font = new Font(stk.Info().TextFont, (float)stk.Info().TextFontSize,
                                        stk.Info().TextFontStyle);
                InputML.TextChanged += new System.EventHandler(this.InputML_TextChanged);
                int i = (stk.Info().IsStroke ? 1 : 0) +
                        (stk.Info().IsFilledWhite ? 2 : 0) +
                        (stk.Info().IsFilledBlack ? 4 : 0);
                boxingCb.Text = boxingCb.Items[i].ToString();

                Saved_Txt = InputML.Text;
                Saved_Da = stk.DrawingAttributes.Clone();
                Saved_Font = (Font)FontDlg.Font.Clone();
                Saved_Frame = stk.Info().IsStroke;
                Saved_White = stk.Info().IsFilledWhite;
                Saved_Black = stk.Info().IsFilledBlack;
                if (ML)
                    InputML.SelectAll();
                else
                    InputSL.SelectAll();
            }
        }

        public void TextIn(string txt)
        {
            if (InputML.Visible)
                InputML.Text=txt;
            else
                InputSL.Text=txt;
        }

        public string TextOut()
        {
            if (InputML.Visible)
                return InputML.Text;
            else
                return InputSL.Text;
        }

        private void FontBtn_Click(object sender, EventArgs e)
        {
            if (FontDlg.ShowDialog() == DialogResult.OK)
            {
                stroke.Info().TextFont = FontDlg.Font.Name;
                stroke.Info().TextFontSize = (double)FontDlg.Font.Size;
                stroke.Info().TextFontStyle = FontDlg.Font.Style;
                string st=InputML.Text;
                // to run event for refresh
                InputML.Text = "";InputML.Text = st;
            }
        }

        private void ColorBtn_Click(object sender, EventArgs e)
        {
            PenModifyDlg dlg = new PenModifyDlg(Root);
            DrawingAttributes da = stroke.DrawingAttributes.Clone();
            //dlg.hideWidth();
            if (dlg.ModifyPen(ref da))
            {
                stroke.DrawingAttributes = da;
                Root.FormDisplay.ClearCanvus();
                Root.FormDisplay.DrawStrokes();
                Root.FormDisplay.UpdateFormDisplay(true);
            }
        }

        private void InputML_TextChanged(object sender, EventArgs e)
        {
            string t = ((TextBox)sender).Text;
            if (t.Length == 0) t = " ";
            stroke.Info().Clear(Root.TEXT_GUID);
            stroke.Info().Text = t;
            if(!stroke.Info().IsTag)
                Root.FormCollection.ComputeTextBoxSize(ref stroke);
            Root.FormDisplay.ClearCanvus();
            Root.FormDisplay.DrawStrokes();
            Root.FormDisplay.UpdateFormDisplay(true);
        }

        private void TB_CtrlAPressed(object sender, KeyPressEventArgs e)
        {
            if (e.KeyChar == Convert.ToChar(1))
            {
                (sender as TextBox).SelectAll();
                e.Handled = true;
            }

        }

        private void btCancel_Click(object sender, EventArgs e)
        {
            if(stroke != null )
            {
                InputML.Text = Saved_Txt;
                stroke.Info().TextFont = Saved_Font.Name;
                stroke.Info().TextFontSize = (double)Saved_Font.Size;
                stroke.Info().TextFontStyle = Saved_Font.Style;
                Root.FormCollection.ComputeTextBoxSize(ref stroke);
                stroke.DrawingAttributes = Saved_Da;
                if (Saved_Frame)
                    stroke.Info().IsStroke = true;
                else
                    stroke.Info().IsStroke = false;

                if (Saved_Black)
                {
                    stroke.Info().IsFilledWhite = false;
                    stroke.Info().IsFilledBlack = true;
                }
                else if (Saved_White)
                {
                    stroke.Info().IsFilledBlack = false;
                stroke.Info().IsFilledWhite = true;
                }
                else
                {
                    stroke.Info().IsFilledBlack = false;
                    stroke.Info().IsFilledWhite = false;
                }
            }
        }

        private void boxingCb_TextChanged(object sender, EventArgs e)
        {
            int i = boxingCb.Items.IndexOf(boxingCb.Text);
            if ((i&1)!=0)
                stroke.Info().IsStroke = true;
            else
                stroke.Info().IsStroke = false;

            if ((i & 4) != 0)
            {
                stroke.Info().IsFilledWhite = false;
                stroke.Info().IsFilledBlack = true;
            }
            else if ((i & 2) != 0)
            {
                stroke.Info().IsFilledBlack = false;
                stroke.Info().IsFilledWhite = true;
            }
            else
            {
                stroke.Info().IsFilledBlack = false;
                stroke.Info().IsFilledWhite = false;
            }
            Root.FormDisplay.ClearCanvus();
            Root.FormDisplay.DrawStrokes();
            Root.FormDisplay.UpdateFormDisplay(true);
        }

        private void FormInput_PreviewKeyDown(object sender, PreviewKeyDownEventArgs e)
        {
            if (e.Control && (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Return ))
            {
                this.DialogResult = DialogResult.OK;
                this.Close();                
            }
        }

        private void VisibleCb_CheckedChanged(object sender, EventArgs e)
        {
            this.Opacity=VisibleCb.Checked?Root.TextDlgHiddenOpacity:1;
            if (this.InputML.Visible)
                this.InputML.Select();
            else
                this.InputML.Select();
        }
    }
}
