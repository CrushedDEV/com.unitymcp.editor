using System;
using System.IO;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace UnityMcp.Transport
{
    /// <summary>
    /// Conexión WebSocket (RFC 6455) mínima sobre un <see cref="TcpClient"/>.
    /// Implementa el handshake, el (des)enmascarado de frames de texto y los
    /// frames de control (ping/pong/close). No depende de librerías externas.
    ///
    /// Diseñada para un único par server↔cliente (el servidor MCP). El bucle de
    /// lectura corre en su propio hilo; las escrituras están sincronizadas.
    /// </summary>
    internal sealed class WebSocketConnection : IDisposable
    {
        private const string WsGuid = "258EAFA5-E914-47DA-95CA-C5AB0DC85B11";

        private readonly TcpClient _client;
        private readonly NetworkStream _stream;
        private readonly object _writeLock = new object();
        private volatile bool _closed;

        public event Action<string> OnMessage;
        public event Action OnClose;

        public bool IsOpen => !_closed && _client.Connected;

        private WebSocketConnection(TcpClient client)
        {
            _client = client;
            _stream = client.GetStream();
        }

        /// <summary>
        /// Realiza el handshake HTTP de upgrade. Devuelve null si la petición no
        /// es un handshake WebSocket válido.
        /// </summary>
        public static WebSocketConnection TryAccept(TcpClient client)
        {
            var conn = new WebSocketConnection(client);
            if (!conn.Handshake())
            {
                conn.Dispose();
                return null;
            }
            return conn;
        }

        private bool Handshake()
        {
            string request = ReadHttpRequest();
            if (string.IsNullOrEmpty(request)) return false;

            string key = null;
            foreach (var line in request.Split('\n'))
            {
                int idx = line.IndexOf(':');
                if (idx <= 0) continue;
                var header = line.Substring(0, idx).Trim();
                if (header.Equals("Sec-WebSocket-Key", StringComparison.OrdinalIgnoreCase))
                    key = line.Substring(idx + 1).Trim();
            }
            if (string.IsNullOrEmpty(key)) return false;

            string accept;
            using (var sha1 = SHA1.Create())
            {
                var hash = sha1.ComputeHash(Encoding.ASCII.GetBytes(key + WsGuid));
                accept = Convert.ToBase64String(hash);
            }

            var response =
                "HTTP/1.1 101 Switching Protocols\r\n" +
                "Upgrade: websocket\r\n" +
                "Connection: Upgrade\r\n" +
                "Sec-WebSocket-Accept: " + accept + "\r\n\r\n";
            var bytes = Encoding.ASCII.GetBytes(response);
            _stream.Write(bytes, 0, bytes.Length);
            _stream.Flush();
            return true;
        }

        private string ReadHttpRequest()
        {
            var sb = new StringBuilder();
            var buffer = new byte[1];
            int consecutiveNewlines = 0;
            int safety = 0;
            while (safety++ < 65536)
            {
                int read = _stream.Read(buffer, 0, 1);
                if (read == 0) return null;
                char c = (char)buffer[0];
                sb.Append(c);
                if (c == '\n') consecutiveNewlines++;
                else if (c != '\r') consecutiveNewlines = 0;
                if (consecutiveNewlines == 2) break; // fin de cabeceras (\r\n\r\n)
            }
            return sb.ToString();
        }

        /// <summary>Bucle de lectura. Bloqueante; llamar desde un hilo dedicado.</summary>
        public void ReadLoop()
        {
            try
            {
                while (!_closed)
                {
                    var message = ReadMessage(out bool isClose);
                    if (isClose) break;
                    if (message != null)
                        OnMessage?.Invoke(message);
                }
            }
            catch (Exception)
            {
                // conexión caída
            }
            finally
            {
                Close();
            }
        }

        private string ReadMessage(out bool isClose)
        {
            isClose = false;
            var payload = new MemoryStream();
            bool finalReceived = false;
            int messageOpcode = 0;

            while (!finalReceived)
            {
                int b0 = _stream.ReadByte();
                int b1 = _stream.ReadByte();
                if (b0 < 0 || b1 < 0) { isClose = true; return null; }

                bool fin = (b0 & 0x80) != 0;
                int opcode = b0 & 0x0F;
                bool masked = (b1 & 0x80) != 0;
                long len = b1 & 0x7F;

                if (len == 126)
                    len = (ReadByteChecked() << 8) | ReadByteChecked();
                else if (len == 127)
                {
                    len = 0;
                    for (int i = 0; i < 8; i++)
                        len = (len << 8) | (uint)ReadByteChecked();
                }

                var mask = new byte[4];
                if (masked) ReadExact(mask, 4);

                var data = new byte[len];
                ReadExact(data, (int)len);
                if (masked)
                    for (int i = 0; i < data.Length; i++)
                        data[i] = (byte)(data[i] ^ mask[i % 4]);

                switch (opcode)
                {
                    case 0x0: // continuation
                        payload.Write(data, 0, data.Length);
                        finalReceived = fin;
                        break;
                    case 0x1: // text
                    case 0x2: // binary
                        messageOpcode = opcode;
                        payload.Write(data, 0, data.Length);
                        finalReceived = fin;
                        break;
                    case 0x8: // close
                        isClose = true;
                        return null;
                    case 0x9: // ping
                        SendFrame(0xA, data); // pong
                        break;
                    case 0xA: // pong
                        break;
                    default:
                        break;
                }

                if (opcode >= 0x8) // los frames de control no pueden fragmentar el mensaje
                    continue;
            }

            if (messageOpcode == 0x2) return null; // binario no soportado
            return Encoding.UTF8.GetString(payload.ToArray());
        }

        private int ReadByteChecked()
        {
            int b = _stream.ReadByte();
            if (b < 0) throw new IOException("Conexión cerrada");
            return b;
        }

        private void ReadExact(byte[] buffer, int count)
        {
            int offset = 0;
            while (offset < count)
            {
                int read = _stream.Read(buffer, offset, count - offset);
                if (read == 0) throw new IOException("Conexión cerrada");
                offset += read;
            }
        }

        public void SendText(string message)
        {
            var payload = Encoding.UTF8.GetBytes(message);
            SendFrame(0x1, payload);
        }

        private void SendFrame(int opcode, byte[] payload)
        {
            if (_closed) return;
            lock (_writeLock)
            {
                try
                {
                    var header = new MemoryStream();
                    header.WriteByte((byte)(0x80 | opcode)); // FIN + opcode
                    long len = payload.Length; // long: los desplazamientos de int se enmascaran mod 32
                    if (len < 126)
                        header.WriteByte((byte)len);
                    else if (len <= ushort.MaxValue)
                    {
                        header.WriteByte(126);
                        header.WriteByte((byte)((len >> 8) & 0xFF));
                        header.WriteByte((byte)(len & 0xFF));
                    }
                    else
                    {
                        header.WriteByte(127);
                        for (int i = 7; i >= 0; i--)
                            header.WriteByte((byte)((len >> (8 * i)) & 0xFF));
                    }
                    var h = header.ToArray();
                    _stream.Write(h, 0, h.Length);
                    if (len > 0) _stream.Write(payload, 0, payload.Length);
                    _stream.Flush();
                }
                catch (Exception)
                {
                    Close();
                }
            }
        }

        public void Close()
        {
            if (_closed) return;
            _closed = true;
            try { SendFrame(0x8, Array.Empty<byte>()); } catch { /* ignore */ }
            try { _stream?.Close(); } catch { /* ignore */ }
            try { _client?.Close(); } catch { /* ignore */ }
            OnClose?.Invoke();
        }

        public void Dispose() => Close();
    }
}
