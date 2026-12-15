using System;
using System.Runtime.InteropServices;
using System.Text;

namespace ARChemLab
{
    // Nearby phones, over Apple's Multipeer Connectivity (Plugins/iOS/LabPeer.mm).
    public static class LabPeers
    {
#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void LabPeer_Model(byte[] buffer, int capacity);
        [DllImport("__Internal")] private static extern void LabPeer_Start(string name, int host);
        [DllImport("__Internal")] private static extern void LabPeer_Stop();
        [DllImport("__Internal")] private static extern int LabPeer_Failed();
        [DllImport("__Internal")] private static extern void LabPeer_Status(byte[] buffer, int capacity);
        [DllImport("__Internal")] private static extern int LabPeer_Rooms(byte[] buffer, int capacity);
        [DllImport("__Internal")] private static extern void LabPeer_Join(string name);
        [DllImport("__Internal")] private static extern int LabPeer_Peers(byte[] buffer, int capacity);
        [DllImport("__Internal")] private static extern void LabPeer_Send(byte[] data, int length, int reliable, string to);
        [DllImport("__Internal")] private static extern int LabPeer_NextSize();
        [DllImport("__Internal")] private static extern int LabPeer_Take(byte[] from, int fromCapacity, byte[] data, int capacity);
        public static bool Available => true;
#else
        private static void LabPeer_Model(byte[] buffer, int capacity) => Encoding.UTF8.GetBytes("Editor").CopyTo(buffer, 0);
        private static void LabPeer_Start(string name, int host) { }
        private static void LabPeer_Stop() { }
        private static int LabPeer_Failed() => 0;
        private static void LabPeer_Status(byte[] buffer, int capacity) => Encoding.UTF8.GetBytes("off").CopyTo(buffer, 0);
        private static int LabPeer_Rooms(byte[] buffer, int capacity) => 0;
        private static void LabPeer_Join(string name) { }
        private static int LabPeer_Peers(byte[] buffer, int capacity) => 0;
        private static void LabPeer_Send(byte[] data, int length, int reliable, string to) { }
        private static int LabPeer_NextSize() => -1;
        private static int LabPeer_Take(byte[] from, int fromCapacity, byte[] data, int capacity) => -1;
        public static bool Available => false;
#endif
        private static readonly byte[] names = new byte[4096], sender = new byte[256];

        public static string Model { get { Array.Clear(names, 0, names.Length); LabPeer_Model(names, names.Length); return Read(names); } }
        public static void Start(string name, bool host) => LabPeer_Start(name, host ? 1 : 0);
        public static void Stop() => LabPeer_Stop();
        public static bool Failed => LabPeer_Failed() != 0;
        // The last thing the connection did, e.g. "browsing" or "found iPhone 4821".
        public static string Status { get { Array.Clear(sender, 0, sender.Length); LabPeer_Status(sender, sender.Length); return Read(sender); } }
        public static void Join(string room) => LabPeer_Join(room);
        public static string[] Rooms() { LabPeer_Rooms(names, names.Length); return Split(); }
        public static string[] Connected() { LabPeer_Peers(names, names.Length); return Split(); }
        public static void Send(byte[] data, bool reliable, string to = "") => LabPeer_Send(data, data.Length, reliable ? 1 : 0, to);

        public static bool Take(out string from, out byte[] data)
        {
            from = "";
            data = null;
            int size = LabPeer_NextSize();
            if (size < 0) return false;
            data = new byte[size];
            if (LabPeer_Take(sender, sender.Length, data, size) < 0) return false;
            from = Read(sender);
            return true;
        }

        private static string Read(byte[] buffer)
        {
            int end = Array.IndexOf(buffer, (byte)0);
            return Encoding.UTF8.GetString(buffer, 0, end < 0 ? buffer.Length : end);
        }

        private static string[] Split() => Read(names).Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
    }
}
