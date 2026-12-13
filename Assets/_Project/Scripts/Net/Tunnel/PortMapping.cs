using System;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace LabyrinthOfEndless.Net.Tunnel
{
    /// <summary>
    /// One port opened on the home router through UPnP, leading to the game's port and nothing
    /// else. The router forgets it by itself after two hours; closing the game takes it back at
    /// once. Routers without UPnP are common and simply mean no such route.
    /// </summary>
    internal sealed class PortMapping : IDisposable
    {
        private const int LeaseSeconds = 7200;
        private static readonly string[] Services =
        {
            "urn:schemas-upnp-org:service:WANIPConnection:1",
            "urn:schemas-upnp-org:service:WANIPConnection:2",
            "urn:schemas-upnp-org:service:WANPPPConnection:1"
        };

        private readonly Uri _control;
        private readonly string _service;
        private bool _removed;

        private PortMapping(Uri control, string service, IPAddress publicAddress, int port)
        {
            _control = control;
            _service = service;
            PublicAddress = publicAddress;
            Port = port;
        }

        public IPAddress PublicAddress { get; }

        public int Port { get; }

        /// <summary>This computer's addresses in home networks, the one with a gateway first.</summary>
        public static IPAddress[] LocalAddresses()
        {
            var found = new System.Collections.Generic.List<IPAddress>();
            foreach (NetworkInterface card in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (card.OperationalStatus != OperationalStatus.Up || card.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                IPInterfaceProperties properties = card.GetIPProperties();
                bool gateway = false;
                foreach (GatewayIPAddressInformation entry in properties.GatewayAddresses)
                    gateway |= entry.Address.AddressFamily == AddressFamily.InterNetwork && !entry.Address.Equals(IPAddress.Any);
                foreach (UnicastIPAddressInformation entry in properties.UnicastAddresses)
                {
                    if (!IsPrivate(entry.Address)) continue;
                    if (gateway) found.Insert(0, entry.Address);
                    else found.Add(entry.Address);
                }
            }

            return found.ToArray();
        }

        /// <summary>An IPv4 address that only exists inside a home or office network.</summary>
        public static bool IsPrivate(IPAddress address)
        {
            if (address.AddressFamily != AddressFamily.InterNetwork) return false;
            byte[] b = address.GetAddressBytes();
            return b[0] == 10 || b[0] == 192 && b[1] == 168 || b[0] == 172 && b[1] >= 16 && b[1] < 32;
        }

        /// <summary>Asks the router for the port. Null when there is no router that would do it.</summary>
        public static Task<PortMapping> Open(IPAddress local, int port)
        {
            return Task.Run(() =>
            {
                try
                {
                    Uri description = FindRouter(local);
                    return description == null ? null : Map(description, local, port);
                }
                catch (Exception)
                {
                    return null;
                }
            });
        }

        public void Dispose()
        {
            if (_removed) return;
            _removed = true;
            try
            {
                Call(_control, _service, "DeletePortMapping",
                    $"<NewRemoteHost></NewRemoteHost><NewExternalPort>{Port}</NewExternalPort><NewProtocol>TCP</NewProtocol>", 1500);
            }
            catch (Exception)
            {
                // The lease runs out by itself.
            }
        }

        private static Uri FindRouter(IPAddress local)
        {
            using (var socket = new UdpClient(new IPEndPoint(local, 0)))
            {
                socket.Client.ReceiveTimeout = 2500;
                byte[] ask = Encoding.ASCII.GetBytes(
                    "M-SEARCH * HTTP/1.1\r\nHOST: 239.255.255.250:1900\r\nMAN: \"ssdp:discover\"\r\nMX: 2\r\nST: urn:schemas-upnp-org:device:InternetGatewayDevice:1\r\n\r\n");
                var everyone = new IPEndPoint(IPAddress.Parse("239.255.255.250"), 1900);
                socket.Send(ask, ask.Length, everyone);
                socket.Send(ask, ask.Length, everyone);
                var from = new IPEndPoint(IPAddress.Any, 0);
                string answer = Encoding.ASCII.GetString(socket.Receive(ref from));
                Match match = Regex.Match(answer, @"(?im)^location:\s*(http://\S+)");
                if (!match.Success) return null;
                var address = new Uri(match.Groups[1].Value);
                // The description must come from the device that answered, not from a place it names.
                return address.Host == from.Address.ToString() && IsPrivate(from.Address) ? address : null;
            }
        }

        private static PortMapping Map(Uri description, IPAddress local, int port)
        {
            string xml = Read(WebRequest.Create(description), 3000);
            foreach (string service in Services)
            {
                int at = xml.IndexOf(service, StringComparison.Ordinal);
                if (at < 0) continue;
                Match match = Regex.Match(xml.Substring(at), @"<controlURL>\s*([^<]+?)\s*</controlURL>");
                if (!match.Success) continue;
                var control = new Uri(description, match.Groups[1].Value);
                if (control.Host != description.Host) continue;
                Match address = Regex.Match(Call(control, service, "GetExternalIPAddress", string.Empty, 3000),
                    @"<NewExternalIPAddress>\s*([0-9.]+)\s*<");
                // Behind a provider's shared address the mapping would lead nowhere.
                if (!address.Success || !IPAddress.TryParse(address.Groups[1].Value, out IPAddress outside) || IsPrivate(outside) || IsShared(outside)) return null;
                Call(control, service, "AddPortMapping",
                    $"<NewRemoteHost></NewRemoteHost><NewExternalPort>{port}</NewExternalPort><NewProtocol>TCP</NewProtocol><NewInternalPort>{port}</NewInternalPort>" +
                    $"<NewInternalClient>{local}</NewInternalClient><NewEnabled>1</NewEnabled><NewPortMappingDescription>Game</NewPortMappingDescription><NewLeaseDuration>{LeaseSeconds}</NewLeaseDuration>", 3000);
                return new PortMapping(control, service, outside, port);
            }

            return null;
        }

        private static bool IsShared(IPAddress address)
        {
            byte[] b = address.GetAddressBytes();
            return b[0] == 100 && b[1] >= 64 && b[1] < 128 || b[0] == 0;
        }

        private static string Call(Uri control, string service, string action, string arguments, int timeout)
        {
            byte[] body = Encoding.UTF8.GetBytes(
                "<?xml version=\"1.0\"?><s:Envelope xmlns:s=\"http://schemas.xmlsoap.org/soap/envelope/\" s:encodingStyle=\"http://schemas.xmlsoap.org/soap/encoding/\"><s:Body>" +
                $"<u:{action} xmlns:u=\"{service}\">{arguments}</u:{action}></s:Body></s:Envelope>");
            var request = (HttpWebRequest)WebRequest.Create(control);
            request.Method = "POST";
            request.ContentType = "text/xml; charset=\"utf-8\"";
            request.Headers["SOAPAction"] = $"\"{service}#{action}\"";
            request.Timeout = timeout;
            using (Stream stream = request.GetRequestStream()) stream.Write(body, 0, body.Length);
            return Read(request, timeout);
        }

        private static string Read(WebRequest request, int timeout)
        {
            request.Timeout = timeout;
            // A router is asked directly, never through a proxy.
            request.Proxy = null;
            using (WebResponse response = request.GetResponse())
            using (var reader = new StreamReader(response.GetResponseStream()))
            {
                return reader.ReadToEnd();
            }
        }
    }
}
