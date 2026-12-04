using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace PeopleBudget.ScriptsUtils.CloseWorkflowAi;

/// <summary>
/// Reads the Windows extended TCP table (iphlpapi) to discover which processes
/// are listening on a given local port, for both IPv4 and IPv6.
/// </summary>
internal static partial class TcpTable
{
    private const int AddressFamilyIpv4 = 2;
    private const int AddressFamilyIpv6 = 23;
    private const int TableClassOwnerPidListener = 3;
    private const uint ResultSuccess = 0;
    private const uint ResultInsufficientBuffer = 122;

    private const int Ipv4RowSize = 24;
    private const int Ipv4LocalPortOffset = 8;
    private const int Ipv4OwningProcessIdOffset = 20;

    private const int Ipv6RowSize = 56;
    private const int Ipv6LocalPortOffset = 20;
    private const int Ipv6OwningProcessIdOffset = 52;

    [LibraryImport("iphlpapi.dll")]
    private static partial uint GetExtendedTcpTable(
        IntPtr table,
        ref int tableSize,
        int order,
        int addressFamily,
        int tableClass,
        int reserved);

    /// <summary>
    /// Returns the distinct process ids listening on <paramref name="port"/>.
    /// </summary>
    /// <param name="port">Local TCP port to inspect.</param>
    public static IReadOnlyCollection<int> FindListeningProcessIds(int port)
    {
        HashSet<int> processIds = [];

        Collect(ReadTable(AddressFamilyIpv4), Ipv4RowSize, Ipv4LocalPortOffset, Ipv4OwningProcessIdOffset, port, processIds);
        Collect(ReadTable(AddressFamilyIpv6), Ipv6RowSize, Ipv6LocalPortOffset, Ipv6OwningProcessIdOffset, port, processIds);

        return processIds;
    }

    private static void Collect(
        byte[] table,
        int rowSize,
        int localPortOffset,
        int owningProcessIdOffset,
        int port,
        HashSet<int> processIds)
    {
        if (table.Length < sizeof(uint))
        {
            return;
        }

        uint rowCount = BinaryPrimitives.ReadUInt32LittleEndian(table);
        for (uint index = 0; index < rowCount; index++)
        {
            int rowStart = sizeof(uint) + ((int)index * rowSize);
            if (rowStart + rowSize > table.Length)
            {
                return;
            }

            uint rawPort = BinaryPrimitives.ReadUInt32LittleEndian(table.AsSpan(rowStart + localPortOffset));
            if (ToHostPort(rawPort) != port)
            {
                continue;
            }

            uint processId = BinaryPrimitives.ReadUInt32LittleEndian(table.AsSpan(rowStart + owningProcessIdOffset));
            if (processId > 4)
            {
                processIds.Add((int)processId);
            }
        }
    }

    private static int ToHostPort(uint rawPort)
    {
        return (int)(((rawPort & 0x000000FF) << 8) | ((rawPort & 0x0000FF00) >> 8));
    }

    private static byte[] ReadTable(int addressFamily)
    {
        int tableSize = 0;
        uint result = GetExtendedTcpTable(IntPtr.Zero, ref tableSize, 0, addressFamily, TableClassOwnerPidListener, 0);
        if (result != ResultInsufficientBuffer && result != ResultSuccess)
        {
            return [];
        }

        if (tableSize <= 0)
        {
            return [];
        }

        IntPtr buffer = Marshal.AllocHGlobal(tableSize);
        try
        {
            result = GetExtendedTcpTable(buffer, ref tableSize, 0, addressFamily, TableClassOwnerPidListener, 0);
            if (result != ResultSuccess)
            {
                return [];
            }

            byte[] table = new byte[tableSize];
            Marshal.Copy(buffer, table, 0, tableSize);
            return table;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }
}
