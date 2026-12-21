using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Ink;
using System.Net.WebSockets;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Text;
using System.Security.Cryptography;
using System.Drawing.Imaging;
using System.Globalization;
using System.Drawing.Drawing2D;
using System.Text.RegularExpressions;

namespace gInk
{
    using ListPoint = List<Point>;

    /// <summary>Saves and loads the strokes files.</summary>
    public partial class FormCollection
    {
        public void SaveStrokes(string fn= "ppinkSav.txt")
        {
            string outp = "";
            int l;
            DrawingAttributes da;
            using (FileStream fileout = File.Create(fn, 10, FileOptions.Asynchronous))
            {
                void writeUtf(string st)
                {
                    byte[] by = Encoding.UTF8.GetBytes(st);
                    fileout.Write(by, 0, by.Length);
                }
                writeUtf("# ppInk Stroke restoration\n");
                writeUtf("# gOneStrokeCanvus : ");
                writeUtf("# "+Root.FormDisplay.gOneStrokeCanvus.DpiX.ToString()+"; "+ Root.FormDisplay.gOneStrokeCanvus.DpiY.ToString()+"/"+
                         Root.FormDisplay.gOneStrokeCanvus.PageScale.ToString()+"-"+ Root.FormDisplay.gOneStrokeCanvus.PageUnit.ToString()+"/"+
                         Root.FormDisplay.gOneStrokeCanvus.RenderingOrigin.ToString()+"\n");
                Point pt;
                pt = new Point(0, 0);
                IC.Renderer.PixelToInkSpace(Root.FormDisplay.gOneStrokeCanvus,ref pt);
                writeUtf("#P2IS 0,0 -> " + pt.ToString() + "\n");

                pt = new Point(1920, 1080);
                IC.Renderer.PixelToInkSpace(Root.FormDisplay.gOneStrokeCanvus, ref pt);
                writeUtf("#P2IS 1920,1080 -> " + pt.ToString() + "\n");
                
                pt = new Point(0, 0);
                IC.Renderer.InkSpaceToPixel(Root.FormDisplay.gOneStrokeCanvus, ref pt);
                writeUtf("#IS2P 0,0 -> " + pt.ToString() + "\n");

                pt = new Point(10000, 20000);
                IC.Renderer.InkSpaceToPixel(Root.FormDisplay.gOneStrokeCanvus, ref pt);
                writeUtf("#IS2P 10000,20000 -> " + pt.ToString() + "\n");

                pt = new Point(20000, 10000);
                IC.Renderer.InkSpaceToPixel(Root.FormDisplay.gOneStrokeCanvus, ref pt);
                writeUtf("#IS2P 20000,10000 -> " + pt.ToString() + "\n");

                System.Windows.Forms.Control II = FromHandle(IC.Handle);
                writeUtf("# IC.Handle : ");

                pt = new Point(0, 0);
                IC.Renderer.PixelToInkSpace(IC.Handle, ref pt);
                writeUtf("#P2IS 0,0 -> " + pt.ToString() + "\n");

                pt = new Point(1920, 1080);
                IC.Renderer.PixelToInkSpace(IC.Handle, ref pt);
                writeUtf("#P2IS 1920,1080 -> " + pt.ToString() + "\n");

                pt = new Point(0, 0);
                IC.Renderer.InkSpaceToPixel(IC.Handle, ref pt);
                writeUtf("#IS2P 0,0 -> " + pt.ToString() + "\n");

                pt = new Point(10000, 20000);
                IC.Renderer.InkSpaceToPixel(IC.Handle, ref pt);
                writeUtf("#IS2P 10000,20000 -> " + pt.ToString() + "\n");

                pt = new Point(20000, 10000);
                IC.Renderer.InkSpaceToPixel(IC.Handle, ref pt);
                writeUtf("#IS2P 20000,10000 -> " + pt.ToString() + "\n");

                foreach (Stroke st in Root.FormCollection.IC.Ink.Strokes)
                {
                    l = st.GetPoints().Length;
                    writeUtf("ID = " + st.Id.ToString() + "\nguid(" + l.ToString() + ") =");
                    outp = "";
                    foreach(Guid g in st.PacketDescription)
                    {
                        TabletPropertyMetrics m = st.GetPacketDescriptionPropertyMetrics(g);
                        outp += string.Format(CultureInfo.InvariantCulture,";{0},{1},{2},{3},{4}",g,m.Minimum,m.Resolution,m.Maximum,m.Units);
                    }
                    writeUtf(outp.Substring(1));
                    writeUtf("\n");
                    /*outp = "";                    
                    for (int i = 0; i < l; i++)
                    {
                        p = st.GetPoint(i);
                        outp += p.X + "," + p.Y + ";";
                    }
                    writeUtf(outp + "\n");*/
                    foreach (int i in st.GetPacketData())
                    {
                        writeUtf(";" + i.ToString());
                    }
                    writeUtf("\n");
                    Rectangle r=st.GetBoundingBox();
                    outp = "# boxed in " + r.Location.ToString() + " - " + r.Size.ToString()+"\n";
                    writeUtf(outp);
                    da = st.DrawingAttributes;
                    writeUtf("DA = Color [A=255, R=" + da.Color.R.ToString() + ", G=" + da.Color.G.ToString() + ", B=" + da.Color.B.ToString() + "] T=" + da.Transparency 
                             + (da.FitToCurve ? ", Fit, W=" : ", NotFit, W=") + da.Width.ToString() + ", S="+Root.LineStyleToString(da.ExtendedProperties)+"\n");
                    outp = "";
                    foreach (ExtendedProperty pr in st.ExtendedProperties)
                    {
                        //outp += pr.Id.ToString() + " (" + pr.Data.GetType() + ") :" + Encoding.UTF8.GetString(Encoding.Default.GetBytes(pr.Data.ToString())).Replace('\n','\r') + "\n";
                        if(pr.Id == Root.LISTOFPOINTS_GUID)
                        {
                            outp += pr.Id.ToString() + "%List:" + string.Join(";", StoredPatternPoints[(int)pr.Data])+"\n";                            
                        }
                        else
                            outp += pr.Id.ToString() + "%" + pr.Data.GetType() + ":" + pr.Data.ToString().Replace("\r", "").Replace('\n', '\a') + "\n";
                    }
                    outp += "}\n";
                    writeUtf(outp);
                }
            }
        }

        private TabletPropertyMetricUnit TabletPropertyMetricUnitFromString(string s)
        {
            if (s[0] == 'C')
                return TabletPropertyMetricUnit.Centimeters;
            else if (s[0] == 'D')
                return TabletPropertyMetricUnit.Degrees;
            else if (s[0] == 'G')
                return TabletPropertyMetricUnit.Grams;
            else if (s[0] == 'I')
                return TabletPropertyMetricUnit.Inches;
            else if (s[0] == 'P')
                return TabletPropertyMetricUnit.Pounds;
            else if (s[0] == 'R')
                return TabletPropertyMetricUnit.Radians;
            else if (s[0] == 'S')
                return TabletPropertyMetricUnit.Seconds;
            else
                return TabletPropertyMetricUnit.Default;
        }

        public void LoadStrokes(string fn = "ppinkSav.txt")
        {
            if (!File.Exists(fn))
                return;
            using (StreamReader fileout = new StreamReader(fn, System.Text.Encoding.UTF8))
            {
                int j, l;
                Stroke stk=null;
                string st;
                    
                st = fileout.ReadLine();
                if (!st.StartsWith("# ppInk"))
                    return;
                do
                {
                    st = fileout.ReadLine();
                }
                while (st !=null && st.StartsWith("#"));
                while (st !=null && st.StartsWith("ID"))
                {
                    do
                    {
                        st = fileout.ReadLine();
                    }
                    while (st.StartsWith("#"));
                    //                    writeUtf("ID " + st.Id.ToString() + "; guid(" + l.ToString() + ") = ");                    
                    if (!st.StartsWith("guid"))
                        return;
                    j = st.IndexOf("=");                  
                    TabletPropertyDescriptionCollection td = new TabletPropertyDescriptionCollection();
                    foreach(string s in st.Substring(j + 1).Split(';'))
                    {//CultureInfo.InvariantCulture,";{0},{1},{2},{3},{4}",g,m.Minimum,m.Resolution,m.Maximum,m.Units
                        string[] sa = s.Split(',');
                        Guid g = Guid.Parse(sa[0]);
                        TabletPropertyMetrics m = new TabletPropertyMetrics()
                        {
                            Minimum = int.Parse(sa[1]),
                            Resolution = float.Parse(sa[2], CultureInfo.InvariantCulture),
                            Maximum = int.Parse(sa[3]),
                            Units = TabletPropertyMetricUnitFromString(sa[4])
                        };
                        td.Add(new TabletPropertyDescription(g, m));
                    }
                    do
                    {
                        st = fileout.ReadLine();
                    }
                    while (st.StartsWith("#"));
                    if(!st.StartsWith(";"))
                        return;
                    int[] a = Array.ConvertAll(st.Substring(1).Split(';'), int.Parse);
                    stk = IC.Ink.CreateStroke(a, td);

                    do
                    {
                        st = fileout.ReadLine();
                    }
                    while (st.StartsWith("#"));

                    if (!st.StartsWith("DA"))
                        return;
                    j = st.IndexOf("R=")+2;
                    l = st.IndexOf(",", j);
                    int R = int.Parse(st.Substring(j, l - j));
                    j = st.IndexOf("G=") + 2;
                    l = st.IndexOf(",", j);
                    int G = int.Parse(st.Substring(j, l - j));
                    j = st.IndexOf("B=") + 2;
                    l = st.IndexOf("]", j);
                    int B = int.Parse(st.Substring(j, l - j));
                    stk.DrawingAttributes.Color = Color.FromArgb(R, G, B);
                    j = st.IndexOf("T=") + 2;
                    l = st.IndexOf(",", j);
                    stk.DrawingAttributes.Transparency = byte.Parse(st.Substring(j, l - j));
                    stk.DrawingAttributes.FitToCurve = !st.Contains("NotFit");
                    j = st.IndexOf("W=") + 2;
                    l = st.IndexOf(",", j);
                    stk.DrawingAttributes.Width = float.Parse(st.Substring(j, l - j), CultureInfo.InvariantCulture);
                    j = st.IndexOf("S=") + 2;
                    if (j > 0)
                    {
                        l = st.Length;
                        DashStyle ds = Root.LineStyleFromString(st.Substring(j, l - j));
                        if (ds != DashStyle.Custom)
                        {
                            stk.DrawingAttributes.ExtendedProperties.Add(Root.DASHED_LINE_GUID, ds);
                        }
                        //else
                        //    stk.DrawingAttributes.ExtendedProperties.Unset(Root.DASHED_LINE_GUID);
                    }
                    //else
                    //    stk.DrawingAttributes.ExtendedProperties.Unset(Root.DASHED_LINE_GUID);
                    do
                    {
                        st = fileout.ReadLine();
                    }
                    while (st.StartsWith("#"));
                    Guid guid;
                    while(st != "}")
                    {
                        j = st.IndexOf('%');
                        guid = new Guid(st.Substring(0, j));
                        j++;
                        l = st.IndexOf(':', j);
                        string st1 = st.Substring(j, l - j);
                        string st2 = st.Substring(l + 1);
                        object obj = null;
                        if (guid == Root.LISTOFPOINTS_GUID)
                        {
                            st2=st2.Replace("{X=", "").Replace(",Y=", ",").Replace("}", "");
                            ListPoint pts = new ListPoint();
                            foreach(String s1 in st2.Split(';'))
                            {
                                if (s1 == "") continue;
                                String[] ss1 = s1.Split(',');
                                pts.Add(new Point(int.Parse(ss1[0]), int.Parse(ss1[1])));
                            }
                            StoredPatternPoints.Add(pts);
                            obj = StoredPatternPoints.Count-1;
                        }
                        else
                        {
                            if (st.Contains("Int"))
                                try
                                {
                                    obj = int.Parse(st2);
                                }
                                catch
                                {
                                    obj = Int64.Parse(st2); // for Fading...
                                }
                            else if (st.Contains("Bool"))
                                obj = bool.Parse(st2);
                            else if (st.Contains("Single"))
                                obj = float.Parse(st2, CultureInfo.InvariantCulture);
                            else if (st.Contains("Double"))
                                obj = double.Parse(st2, CultureInfo.InvariantCulture);
                            else if (st.Contains("String"))
                                obj = st2.Replace('\a', '\n');
                            if (guid == Root.IMAGE_GUID && !ClipartsDlg.Originals.ContainsKey(st2))
                            {
                                try { ClipartsDlg.LoadImage(st2); } catch { }
                            }
                            if (guid == Root.ANIMATIONFRAMEIMG_GUID)
                            {
                                AnimationStructure ani = buildAni(stk.Info().ImageFile);
                                Animations.Add(AniPoolIdx, ani);
                                stk.Info().AnimationFrame = AniPoolIdx;
                                AniPoolIdx++;
                            }
                        }
                        stk.ExtendedProperties.Add(guid, obj);
                        do
                        {
                            st = fileout.ReadLine();
                        }
                        while (st.StartsWith("#"));
                    }
                    if (stk.Info().HasArrowStart)
                    {
                        double theta = Math.Atan2(stk.Info().ArrowEndY - stk.Info().ArrowStartY,
                                                  stk.Info().ArrowEndX - stk.Info().ArrowStartX);
                        Bitmap bmp = PrepareArrowBitmap(Root.ArrowHead[Root.CurrentArrow], stk.DrawingAttributes.Color, stk.DrawingAttributes.Transparency,
                                                   Root.HiMetricToPixel(stk.DrawingAttributes.Width), (float)theta, out l);
                        StoredArrowImages.Add(bmp);
                        stk.Info().ArrowStartIndex = StoredArrowImages.Count - 1;
                    }
                    if (stk.Info().HasArrowEnd)
                    {
                        double theta = Math.Atan2(stk.Info().ArrowEndY - stk.Info().ArrowStartY,
                                                  stk.Info().ArrowEndX - stk.Info().ArrowStartX);
                        Bitmap bmp = PrepareArrowBitmap(Root.ArrowTail[Root.CurrentArrow], stk.DrawingAttributes.Color, stk.DrawingAttributes.Transparency,
                                                   Root.HiMetricToPixel(stk.DrawingAttributes.Width), (float)(Math.PI + theta), out l);
                        StoredArrowImages.Add(bmp);
                        stk.Info().ArrowEndIndex = StoredArrowImages.Count - 1;

                    }
                    stk.DrawingAttributes = stk.DrawingAttributes.Clone();
                    IC.Ink.Strokes.Add(stk);
                    do
                    {
                        st = fileout.ReadLine();
                    }
                    while (st!=null && st.StartsWith("#"));
                }
            }
            Root.UponAllDrawingUpdate = true;
        }

        public void btLoad_Click(object sender, EventArgs e)
        {
            bool? lp = BeginToolbarClick(ref sender);
            if (lp != null)
                CmdLoadStrokes(lp.Value);
        }

        /// <summary>Command behind btLoad_Click; longPress = long click, right click or long hotkey press.</summary>
        public void CmdLoadStrokes(bool longPress)
        {
            if (longPress)
            {
                if (SaveStrokeFile == "")
                    SaveStrokeFile = Path.GetFullPath(Environment.ExpandEnvironmentVariables(Root.SaveStrokesPath + "trunk.strokes.txt"));
                using (OpenFileDialog openFileDialog = new OpenFileDialog())
                {
                    openFileDialog.InitialDirectory = Path.GetDirectoryName(SaveStrokeFile); 
                    openFileDialog.Filter = "strokes files(*.strokes.txt)|*.strokes.txt|All files (*.*)|*.*";
                    openFileDialog.FilterIndex = 1;
                    AllowInteractions(true);
                    DialogResult rst = openFileDialog.ShowDialog();
                    AllowInteractions(false);
                    if ( rst == DialogResult.OK)
                    {
                        SaveStrokeFile = openFileDialog.FileName;
                        toolTip.SetToolTip(this.btLoad, String.Format(Root.Local.LoadStroke, Path.GetFileName(SaveStrokeFile).Replace(".stroke.txt","")));
                        toolTip.SetToolTip(this.btSave, String.Format(Root.Local.SaveStroke, Path.GetFileName(SaveStrokeFile).Replace(".stroke.txt", "")));
                    }
                    else
                        return;
                }
            }
            if (SaveStrokeFile == "")
                LoadStrokes(Document.AutoSaveFile);
            else
                LoadStrokes(SaveStrokeFile);
            SaveUndoStrokes();
            Root.UponAllDrawingUpdate = true;
        }

        public void btSave_Click(object sender, EventArgs e)
        {
            bool? lp = BeginToolbarClick(ref sender);
            if (lp != null)
                CmdSaveStrokes(lp.Value);
        }

        /// <summary>Command behind btSave_Click; longPress = long click, right click or long hotkey press.</summary>
        public void CmdSaveStrokes(bool longPress)
        {
            do
            {
                if ((longPress)|| SaveStrokeFile == "")
                {
                    string sav = SaveStrokeFile;
                    if (SaveStrokeFile == "")
                        SaveStrokeFile = Path.GetFullPath(Environment.ExpandEnvironmentVariables(Root.SaveStrokesPath))+"Trunk.strokes.txt";
                    using (SaveFileDialog FileDialog = new SaveFileDialog())
                    {
                        FileDialog.InitialDirectory = Path.GetDirectoryName(SaveStrokeFile);
                        FileDialog.Filter = "strokes files(*.strokes.txt)|*.strokes.txt|All files (*.*)|*.*";
                        FileDialog.FilterIndex = 1;
                        AllowInteractions(true);
                        DialogResult rst = FileDialog.ShowDialog();
                        AllowInteractions(false);
                        if (rst == DialogResult.OK)
                        {
                            SaveStrokeFile = FileDialog.FileName;
                            toolTip.SetToolTip(this.btLoad, String.Format(Root.Local.LoadStroke, Path.GetFileName(SaveStrokeFile).Replace(".stroke.txt", "")));
                            toolTip.SetToolTip(this.btSave, String.Format(Root.Local.SaveStroke, Path.GetFileName(SaveStrokeFile).Replace(".stroke.txt", "")));
                        }
                        else
                        {
                            SaveStrokeFile = sav;
                            return;
                        }
                    }
                }
            }
            while (!(!File.Exists(SaveStrokeFile) || MessageBox.Show(string.Format(Root.Local.StrokeFileExists, SaveStrokeFile), Root.Local.SaveStroke, MessageBoxButtons.OKCancel) == DialogResult.OK));
            try
            {
                SaveStrokes(SaveStrokeFile);
            }
            catch(Exception ex)
            {
                MessageBox.Show($"error saving into {SaveStrokeFile}");
                string errorMsg = "Silent exception logged \r\n:"+ex.Message + "\r\n\r\nStack Trace:\r\n" + ex.StackTrace + "\r\n\r\n";
                Program.WriteErrorLog(errorMsg);
            };
        }
    }
}
