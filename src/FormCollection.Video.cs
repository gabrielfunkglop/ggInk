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

    /// <summary>Video recording through OBS (WebSocket) or FFmpeg.</summary>
    public partial class FormCollection
    {
        private void btVideo_Click(object sender, EventArgs e)
        {
            bool? lp = BeginToolbarClick(ref sender);
            if (lp != null)
                CmdVideo(lp.Value);
        }

        /// <summary>Command behind btVideo_Click; longPress = long click, right click or long hotkey press.</summary>
        public void CmdVideo(bool longPress)
        {
            // long click  = start/stop ; short click = pause(start if not started)/resume
            Poly.Reset();
            if (Root.VideoRecordMode == VideoRecordMode.NoVideo) // button should be hidden but as security we do the check
                return;

            if (Root.VideoRecInProgress == VideoRecInProgress.Stopped) // no recording so we start
            {
                VideoRecordStart();
            }
            else if ((longPress) || Root.VideoRecordMode == VideoRecordMode.OBSBcst) // there is only start/stop for Broadcast 
            {
                VideoRecordStop();
            }
            else if (Root.VideoRecInProgress == VideoRecInProgress.Recording)
            {
                VideoRecordPause();
            }
            else // recording & Shortclick & paused
            {
                VideoRecordResume();
            }
        }

        public void VideoRecordStart()
        {
            Root.VideoRecordCounter += 1;
            if (Root.VideoRecordMode == VideoRecordMode.FfmpegRec)
            {
                Root.VideoRecordWindowInProgress = true;
                btSnap_Click(null, null);
            }
            else
            {
                /*try
                {
                    Console.Write("-->" + (Root.ObsRecvTask == null).ToString());
                    if (Root.ObsRecvTask != null)
                        Console.Write(" ; " + Root.ObsRecvTask.IsCompleted.ToString());
                }
                finally
                {
                    Console.WriteLine();
                }*/
                if (Root.ObsRecvTask == null || Root.ObsRecvTask.IsCompleted)
                {
                    Root.ObsRecvTask = Task.Run(() => ReceiveObsMesgs(this));
                }
                Task.Run(() => ObsStartRecording(this));
            }
        }
        public void VideoRecordStartFFmpeg(Rectangle rect)
        {
            const int VERTRES = 10;
            const int DESKTOPVERTRES = 117;

            IntPtr screenDc = GetDC(IntPtr.Zero);
            int LogicalScreenHeight = GetDeviceCaps(screenDc, VERTRES);
            int PhysicalScreenHeight = GetDeviceCaps(screenDc, DESKTOPVERTRES);
            float ScreenScalingFactor = (float)PhysicalScreenHeight / (float)LogicalScreenHeight;
            ReleaseDC(IntPtr.Zero, screenDc);

            rect.X = (int)(rect.X * ScreenScalingFactor);
            rect.Y = (int)(rect.Y * ScreenScalingFactor);
            rect.Width = (int)(rect.Width * ScreenScalingFactor / 2) * 2;
            rect.Height = (int)(rect.Height * ScreenScalingFactor / 2) * 2;

            Root.FFmpegProcess = new Process();
            Root.CurrentVideoFileName = Root.ExpandVarCmd(Root.FFMpegFileName, rect.X, rect.Y, rect.Width, rect.Height);
            Root.IndexRecordCounter = 0;
            Root.CurrentVideoStartTime = DateTime.Now;
            string[] cmdArgs = Root.ExpandVarCmd(Root.FFMpegCmd, rect.X, rect.Y, rect.Width, rect.Height).Split(new char[] { ' ' }, 2);
            Console.WriteLine(cmdArgs[0]+" "+cmdArgs[1]);

            Root.FFmpegProcess.StartInfo.FileName = cmdArgs[0];
            Root.FFmpegProcess.StartInfo.Arguments = cmdArgs[1];

            Root.FFmpegProcess.StartInfo.UseShellExecute = false;
            Root.FFmpegProcess.StartInfo.CreateNoWindow = true;
            Root.FFmpegProcess.StartInfo.RedirectStandardInput  = true;
            Root.FFmpegProcess.StartInfo.RedirectStandardOutput = true;
            Root.FFmpegProcess.StartInfo.WindowStyle = ProcessWindowStyle.Minimized;
            Root.FFmpegProcess.Start();
            IntPtr ptr = Root.FFmpegProcess.MainWindowHandle;
            ShowWindow(ptr.ToInt32(), 2);

            Root.VideoRecInProgress = VideoRecInProgress.Recording;
            SetVidBgImage();
            //ExitSnapping();
        }

        DateTime ObsTimeCode;
        static async Task ReceiveObsMesgs(FormCollection frm)
        {
            string HashEncode(string input)
            {
                var sha256 = new SHA256Managed();

                byte[] textBytes = Encoding.ASCII.GetBytes(input);
                byte[] hash = sha256.ComputeHash(textBytes);

                return System.Convert.ToBase64String(hash);
            }

            CancellationToken ct = frm.Root.ObsCancel.Token;
            frm.Root.VideoRecordWindowInProgress = true;
            if (ct.IsCancellationRequested)
            {
                frm.Root.VideoRecordWindowInProgress = false;
                return;
            }
#if !ppInkSmall
            if (frm.Root.ObsWs == null)
            {
                frm.Root.ObsWs = new ClientWebSocket();
                //Console.WriteLine("WS Created");
            }
#else
            return;
#endif
            var rcvBytes = new byte[4096];
            var rcvBuffer = new ArraySegment<byte>(rcvBytes);
            WebSocketReceiveResult rcvResult;
            if (frm.Root.ObsWs.State != WebSocketState.Open)
            {
                try
                {
                    await frm.Root.ObsWs.ConnectAsync(new Uri(frm.Root.ObsUrl), new CancellationTokenSource(200).Token);

                    await SendInWs(frm.Root.ObsWs, "GetAuthRequired", ct);
                    rcvResult = await frm.Root.ObsWs.ReceiveAsync(rcvBuffer, ct);
                    string st = Encoding.UTF8.GetString(rcvBuffer.Array, 0, rcvResult.Count);

                    var ReturnStructure = (Dictionary<string, object>)st.FromJson<object>();
                    if ((ReturnStructure["authRequired"] as bool?) != true)
                        throw new Exception("authentification not required whereas mandatory");
                    string challenge = ReturnStructure["challenge"] as string;// st.Substring(i, j - i);
                    string salt = ReturnStructure["salt"] as string;// st.Substring(i, j - i);

                    string authResponse = HashEncode(HashEncode(frm.Root.ObsPwd + salt) + challenge);
                    await SendInWs(frm.Root.ObsWs, "Authenticate", ct, ",\"auth\": \"" + authResponse + "\"");
                    rcvResult = await frm.Root.ObsWs.ReceiveAsync(rcvBuffer, ct);
                    st = Encoding.UTF8.GetString(rcvBuffer.Array, 0, rcvResult.Count);
                    if (!st.Contains("\"ok\""))
                        throw new Exception("authentification failed");
                }
                catch
                {
                    try
                    {
                        await frm.Root.ObsWs.CloseAsync(WebSocketCloseStatus.PolicyViolation, "Authentication failed", new CancellationTokenSource(200).Token);
                    }
                    catch { };
                    frm.Root.ObsWs = null;
                    frm.Root.ObsRecvTask = null;
                    frm.Root.VideoRecInProgress = VideoRecInProgress.Dead;
                    frm.Root.VideoRecordWindowInProgress = false;
                    frm.Root.ObsCancel.Cancel();
                    frm.btVideo.BackgroundImage = FormCollection.getImgFromDiskOrRes("VidDead", frm.ImageExts);
                }
            }
            frm.Root.VideoRecordWindowInProgress = false;
            while (frm.Root.ObsWs != null && frm.Root.ObsWs.State == WebSocketState.Open && !ct.IsCancellationRequested) // && frm.Root.VideoRecInProgress == VideoRecInProgress.Recording )
            {
                //Console.WriteLine("Awaiting....");
                rcvResult = await frm.Root.ObsWs.ReceiveAsync(rcvBuffer, ct);
                //Console.WriteLine("Received....");
                if (ct.IsCancellationRequested)
                    return;
                string st = Encoding.UTF8.GetString(rcvBuffer.Array, 0, rcvResult.Count);
                //Console.WriteLine("resp = " + st);
                var ReturnStructure = (Dictionary<string, object>)st.FromJson<object>();
                object getFromReturnStructure(string k)
                {
                    object o;
                    if (!ReturnStructure.TryGetValue(k, out o))
                        o = null;
                    return o;
                }

                try { frm.Root.CurrentVideoFileName = ReturnStructure["recordingFilename"] as string; } catch { }
                try
                {
                    string stime = ReturnStructure["recordTimecode"] as string;
                    frm.ObsTimeCode = DateTime.ParseExact(stime, "H:mm:ss.fff", CultureInfo.InvariantCulture);                    
                } catch { }

                if (st.Contains("\"RecordingStopped\""))
                    frm.Root.VideoRecInProgress = VideoRecInProgress.Stopped;
                else if (st.Contains("\"RecordingPaused\""))
                    frm.Root.VideoRecInProgress = VideoRecInProgress.Paused;
                else if (st.Contains("StreamStopping"))
                    frm.Root.VideoRecInProgress = VideoRecInProgress.Stopped;
                else if (st.Contains("StreamStarted"))
                    frm.Root.VideoRecInProgress = VideoRecInProgress.Streaming;
                else if (st.Contains("\"RecordingStarted\"") || st.Contains("\"RecordingStarting\"") || st.Contains("\"RecordingResumed\""))
                    frm.Root.VideoRecInProgress = VideoRecInProgress.Recording;
                // cases from getInitialStatus;
                //else if (st.Contains("\"recording - paused\": true") || st.Contains("\"recording-paused\": true") || st.Contains("\"isRecordingPaused\": true"))
                else if ((getFromReturnStructure("recording-paused") as bool? == true) || (getFromReturnStructure("isRecordingPaused") as bool? == true))
                    frm.Root.VideoRecInProgress = VideoRecInProgress.Paused;
                //else if (st.Contains("\"recording\": true") || st.Contains("\"isRecording\": true"))
                else if ((getFromReturnStructure("recording") as bool? == true)|| (getFromReturnStructure("isRecording") as bool? == true))
                    frm.Root.VideoRecInProgress = VideoRecInProgress.Recording;
                //else if (st.Contains("\"streaming\": true"))
                else if ((getFromReturnStructure("streaming") as bool? == true))
                    frm.Root.VideoRecInProgress = VideoRecInProgress.Streaming;
                //else if (st.Contains("\"recording\": false") || st.Contains("\"isRecording\": false") || st.Contains("\"streaming\": false"))
                else if ((getFromReturnStructure("recording") as bool? != true) && (getFromReturnStructure("isRecording") as bool? != true) && (getFromReturnStructure("streaming") as bool? != true))
                    frm.Root.VideoRecInProgress = VideoRecInProgress.Stopped;
                frm.SetVidBgImage();
                //Console.WriteLine("vidbg " + frm.Root.VideoRecInProgress.ToString());
                // for unknown reasons, button update seems unreliable : robustify repeating update after 100ms
                Thread.Sleep(100);
                frm.SetVidBgImage();
                //Console.WriteLine(frm.btVideo.BackgroundImage.ToString()+" vidbg2 " + frm.Root.UponButtonsUpdate);
            }
            frm.btVideo.BackgroundImage = FormCollection.getImgFromDiskOrRes("VidDead", frm.ImageExts); // the recv task is dead so we put the cross;
            //Console.WriteLine("endoft");
        }

        static async Task ObsStartRecording(FormCollection frm)
        {
            //Console.WriteLine("StartRec");
#if ppInkSmall
            return;
#endif
            while ((frm.Root.ObsWs == null || frm.Root.VideoRecordWindowInProgress) && !frm.Root.ObsCancel.Token.IsCancellationRequested)// frm.Root.ObsWs.State != WebSocketState.Open)
                await Task.Delay(50);
            frm.Root.CurrentIndexFileName = "";
            frm.Root.IndexRecordCounter = 0;
            if (frm.Root.VideoRecordMode == VideoRecordMode.OBSRec)
                await Task.Run(() => SendInWs(frm.Root.ObsWs, "StartRecording", frm.Root.ObsCancel.Token));
            else if (frm.Root.VideoRecordMode == VideoRecordMode.OBSBcst)
                await Task.Run(() => SendInWs(frm.Root.ObsWs, "StartStreaming", frm.Root.ObsCancel.Token));
            await Task.Delay(100);
            await Task.Run(() => SendInWs(frm.Root.ObsWs, "GetStreamingStatus", frm.Root.ObsCancel.Token));
            //Console.WriteLine("ExitStartRec");
        }

        public void VideoRecordStop()
        {
            if (Root.VideoRecordMode == VideoRecordMode.FfmpegRec)
            {
                Root.FFmpegProcess.StandardInput.WriteLine("q");    // to stop properly stops correctly file
                Thread.Sleep(250);
                try { Root.FFmpegProcess.Kill(); } catch { };
                Root.VideoRecInProgress = VideoRecInProgress.Stopped;
                btVideo.BackgroundImage = getImgFromDiskOrRes("VidStop", ImageExts);
                Root.UponButtonsUpdate |= 0x2;
            }
            else
            {
                if (Root.ObsRecvTask == null || Root.ObsRecvTask.IsCompleted)
                {
                    Root.ObsRecvTask = Task.Run(() => ReceiveObsMesgs(this));
                }
                Task.Run(() => ObsStopRecording(this));
            }
            Root.CurrentVideoFileName = "";
            Root.CurrentIndexFileName = "";            
        }

        static async Task ObsStopRecording(FormCollection frm)
        {
            while ((frm.Root.ObsWs == null || frm.Root.VideoRecordWindowInProgress) && !frm.Root.ObsCancel.Token.IsCancellationRequested)// frm.Root.ObsWs.State != WebSocketState.Open)
                await Task.Delay(50);
            if (frm.Root.VideoRecordMode == VideoRecordMode.OBSRec)
                await Task.Run(() => SendInWs(frm.Root.ObsWs, "StopRecording", frm.Root.ObsCancel.Token));
            else if (frm.Root.VideoRecordMode == VideoRecordMode.OBSBcst)
                await Task.Run(() => SendInWs(frm.Root.ObsWs, "StopStreaming", frm.Root.ObsCancel.Token));
        }

        public void VideoRecordPause()
        {
            if (Root.VideoRecordMode == VideoRecordMode.FfmpegRec)
            {
                VideoRecordStop();
            }
            else if (Root.VideoRecordMode == VideoRecordMode.OBSRec)
                Task.Run(() => SendInWs(Root.ObsWs, "PauseRecording", Root.ObsCancel.Token));
            else if (Root.VideoRecordMode == VideoRecordMode.OBSRec)
                Task.Run(() => ObsStopRecording(this));
        }

        public void VideoRecordResume()
        {
            Task.Run(() => SendInWs(Root.ObsWs, "ResumeRecording", Root.ObsCancel.Token));
        }

        static async Task SendInWs(ClientWebSocket ws, string cmd, CancellationToken ct, string parameters = "")
        {
            int i = (int)(DateTime.UtcNow.TimeOfDay.TotalMilliseconds);
            //Console.WriteLine(i.ToString()+" : enter " + cmd);
            string msg = string.Format("{{\"message-id\":\"{0}\",\"request-type\":\"{1}\" {2} }}", i, cmd, parameters);
            byte[] sendBytes = Encoding.UTF8.GetBytes(msg);
            var sendBuffer = new ArraySegment<byte>(sendBytes);
            while ((ws.State != WebSocketState.Open) && !ct.IsCancellationRequested)// frm.Root.ObsWs.State != WebSocketState.Open)
                await Task.Delay(50);
            await ws.SendAsync(sendBuffer, WebSocketMessageType.Text, true, ct);
            //Console.WriteLine("exit " + cmd);
        }
    }
}
