using System.Threading.Tasks;
using Godot;
namespace ScpcbD.Net;

/// <summary>
/// Hosting over the internet without forwarding a port by hand (2026-12-20): the lobby's OPEN TO INTERNET asks the
/// router (UPnP) to pass UDP on the game's port to this PC, and shows the address the others type in JOIN. Only when the
/// host presses it (it changes the router's settings); the mapping is taken down again when the host leaves. Routers
/// with UPnP off, or a carrier NAT, still need the port forwarded by hand.
/// </summary>
public partial class CoopNet
{
    /// <summary>What the lobby shows for internet play ("" = not tried).</summary>
    public string InternetStatus { get; private set; } = "";
    public string InternetAddress { get; private set; } = "";
    public bool InternetBusy { get; private set; }
    Upnp? _upnp;
    bool _mapped;

    /// <summary>Find the router; with <paramref name="map"/>, also open the game's port on it.</summary>
    public void OpenToInternet(bool map = true)
    {
        if (InternetBusy || !_host) return;
        InternetBusy = true; InternetStatus = "Looking for the router...";
        int port = _port;
        Task.Run(() =>
        {
            string status, addr = "";
            try
            {
                var u = new Upnp();
                var err = (Error)u.Discover(2000, 2, "");
                var gw = u.GetGateway();
                if (err != Error.Ok || gw == null || !gw.IsValidGateway()) status = "No UPnP router found. Forward UDP " + port + " to this PC by hand.";
                else
                {
                    addr = u.QueryExternalAddress();
                    if (!map) status = $"Router found ({addr}); port not opened (test).";
                    else
                    {
                        var r = (Upnp.UpnpResult)u.AddPortMapping(port, port, "SCP-CB Unlimited co-op", "UDP", 0);
                        if (r == Upnp.UpnpResult.Success) { status = $"Open. Others JOIN at {addr}" + (port != DefaultPort ? ":" + port : ""); _upnp = u; _mapped = true; }
                        else status = $"The router refused ({r}). Forward UDP {port} to this PC by hand.";
                    }
                }
            }
            catch (System.Exception ex) { status = "UPnP failed: " + ex.Message; }
            CallDeferred(MethodName.InternetDone, status, addr);
        });
    }

    void InternetDone(string status, string addr)
    {
        InternetBusy = false; InternetStatus = status; InternetAddress = addr;
        GD.Print("[net] internet: " + status);
    }

    /// <summary>Leave: the router's port closed again.</summary>
    void CloseInternet()
    {
        if (!_mapped || _upnp == null) return;
        var u = _upnp; int port = _port;
        _mapped = false; _upnp = null;
        Task.Run(() => { try { u.DeletePortMapping(port, "UDP"); } catch (System.Exception) { } });
        GD.Print($"[net] internet: closed UDP {port} on the router");
    }
}
