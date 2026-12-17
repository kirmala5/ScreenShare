using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using ScreenShare.Core;
using ScreenShare.Core.Capture;
using ScreenShare.Core.Encoding;
using ScreenShare.Core.Streaming;

namespace ScreenShare.Server;
{
    class Program
    {
        static async Task Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            Console.InputEncoding = Encoding.UTF8;

            Console.WriteLine("=== ScreenShare - MJPEG Screen Sharing ===");
            Console.Write("Âגוהטעו ןאנמכü: ");
            var password = Console.ReadLine() ?? "adminpw";

            var capturer = new ScreenCapturer(_hub, BuildCaptureOptions(options));

            app.Run();
    }

        app.Use(async (context, next) =>
        {
            if (context.Request.Path == "/")
            {
                context.Response.Redirect("/viewer");
                return;
            }
            await next();
        });

        app.MapGet("/stream", async context =>
        {
            context.Response.ContentType = "multipart/x-mixed-replace; boundary=frame";
            context.Response.Headers["Cache-Control"] = "no-cache, no-store, must-revalidate";
            context.Response.Headers["Cache-Control"] = "private, no-cache, no-store, must-revalidate";
            context.Response.Headers["Cache-Control"] = "private, no-store, must-revalidate, max-age=0";
            context.Response.Headers["Pragma"] = "no-cache";
            context.Response.Headers["Expires"] = "0";

            var boundary = Guid.NewGuid().ToString();
            context.Response.Headers.Add("Connection", "keep-alive");

            await context.Response.WriteAsync($"--{boundary}\r\n");
            await context.Response.Body.WriteAsync(System.Text.Encoding.UTF8.GetBytes($"Content-Type: image/jpeg\\r\\n\\r\\n"));

            while (!_cts.Token.IsCancellationRequested)
            {
                try
                {
                    var frame = await _capturer.CaptureFrameAsync(_cts.Token);
                    if (frame == null) continue;

                    var jpegBytes = frame.Jpeg;
                    await context.Response.Body.WriteAsync(System.Text.Encoding.UTF8.GetBytes($"--{boundary}\\r\\nContent-Type: image/jpeg\\r\\nContent-Length: {jpegBytes.Length}\\r\\n\\r\\n"));
                    await context.Response.Body.WriteAsync(jpegBytes, 0, jpegBytes.Length);
                    await context.Response.Body.FlushAsync();
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[MJPEG] Error: {ex.Message}");
                    break;
                }
            }
        });

        app.Run();
    }

    private static class ViewerPage
    {
        public static string GetHtml()
        {
            return @"""<!DOCTYPE html>" + "" + @"
            <html lang=""ru"">
            <head>
                <meta charset=""UTF-8"">
                <title>ScreenShare - »o????</title>
                <style>
                    body { margin: 0; font-family: Arial, sans-serif; background: #1a1a1a; color: #fff; }
                    .container { max-width: 1000px; margin: 0 auto; padding: 20px; }
                    .header { background: #333; padding: 20px; border-bottom: 2px solid #ff4444; }
                    .header h1 { margin: 0; font-size: 24px; color: #ff4444; }
                    .content { padding: 20px; display: flex; flex-direction: column; gap: 20px; }
                    .video-container { width: 100%; height: 56.25vh; max-height: 500px; background: #000; display: flex; align-items: center; justify-content: center; border: 2px solid #333; border-radius: 8px; margin-bottom: 20px; }
                    .video-player { width: 100%; height: 100%; background: #000; }
                    .controls { display: flex; justify-content: center; gap: 10px; margin-bottom: 20px; }
                    .btn { background: #ff4444; color: white; border: none; padding: 10px 20px; border-radius: 5px; cursor: pointer; font-size: 16px; font-weight: bold; cursor: pointer; }
                    .btn:hover { background: #ff6666; }
                    .btn:disabled { background: #666; cursor: not-allowed; }
                    .stats { font-size: 14px; color: #ccc; }
                    .stats-row { margin-bottom: 5px; }
    }

    private static string EscapeHtml(string text)
    {
        return System.Net.WebUtility.HtmlEncode(text);
    }
    }
