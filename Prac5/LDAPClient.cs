// COS332 - Practical Assignment 5 (LDAP)

/* Connects to OpenLDAP on port 389
RUF RK Spyder
RUF RGT
Lotus Elise
Lotus 3-Eleven
Dodge Viper SRT-10
Caparo T1 

How to run:
  cd ~/Networks332/Prac5
  dotnet run
  Type full car name you want to see 

How to get the MD5 digest for submission:
  dotnet build
  md5sum bin/Debug/net8.0/Prac5
*/ 

using System;
using System.Net.Sockets;
using System.Text;

class LDAPClient
{
    // Configuration
    const string HOST      = "127.0.0.1";
    const int    PORT      = 389;
    const string BASE_DN   = "ou=Automobiles,dc=nodomain"; 
    const string ATTR_SPEED = "description";
    

    TcpClient?    _tcp; // assigned in Connect() before any use
    NetworkStream? _stream;
    int _msgId = 1;   // LDAP message IDs must increase each request

    // Entry Point
    static void Main()
    {
        var client = new LDAPClient();

        Console.WriteLine("  COS332 Prac 5  ─  LDAP Speed Query ");
       
        Console.WriteLine($"  Host   : {HOST}:{PORT}");
        Console.WriteLine($"  Base DN: {BASE_DN}\n");

        try
        {
            client.Connect();
            client.Bind();
            Console.WriteLine();

            while (true)
            {
                Console.Write("Asset name ('quit' to exit): ");
                string input = Console.ReadLine()?.Trim() ?? "";

                if (input.Equals("quit", StringComparison.OrdinalIgnoreCase)
                 || input.Equals("exit", StringComparison.OrdinalIgnoreCase))
                    break;

                if (string.IsNullOrEmpty(input)) continue;

                string? speed = client.SearchSpeed(input);

                Console.WriteLine(speed != null
                    ? $"  → Max speed of '{input}': {speed} km/h\n"
                    : $"  → Asset '{input}' not found under '{BASE_DN}'\n");
            }

            client.Unbind();
            client.Disconnect();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[ERROR] {ex.Message}");
        }
    }

    //  CONNECTION

    // Open a plain TCP socket to the LDAP server
    void Connect()
    {
        _tcp    = new TcpClient(HOST, PORT);
        _stream = _tcp.GetStream();
        Console.WriteLine($"[+] Connected → {HOST}:{PORT}");
    }

    void Disconnect()
    {
        _stream.Close();
        _tcp.Close();
        Console.WriteLine("[+] Disconnected.");
    }
    //  LDAP OPERATIONS

    // Anonymous bind: empty DN + empty password (no auth needed for local testing)
    // RFC 4511 BindRequest: version(3) + name("") + simple[0]("")
    void Bind()
    {
        byte[] payload = Concat(
            EncInt(3),             // LDAPv3
            EncStr(""),            // DN = anonymous
            EncCtxPrim(0, new byte[0])   // [0] simple password = ""
        );
        Send(EncApp(0, payload));  // APPLICATION 0 = BindRequest

        byte[] resp = ReadMsg();
        int code = ParseResultCode(resp);

        if (code == 0)
            Console.WriteLine("[+] Bind successful (code 0 = success).");
        else
            throw new Exception($"Bind failed. LDAP result code: {code}");
    }

    // Search for an asset by cn and return its ATTR_SPEED value
    // RFC 4511 SearchRequest: base, scope=2(wholeSubtree), filter=(cn=name), attrs=[description]
    string? SearchSpeed(string assetName)
    {
        byte[] payload = Concat(
            EncStr(BASE_DN),       // base DN to search under
            EncEnum(2),            // scope: 2 = wholeSubtree
            EncEnum(0),            // derefAliases: 0 = neverDeref
            EncInt(0),             // sizeLimit: 0 = unlimited
            EncInt(0),             // timeLimit: 0 = unlimited
            EncBool(false),        // typesOnly: false
            EncEqFilter("cn", assetName),   // filter: (cn=assetName)
            EncAttrList(ATTR_SPEED)         // only return description attribute
        );
        Send(EncApp(3, payload));  // APPLICATION 3 = SearchRequest

        return CollectResults();
    }

    // RFC 4511: UnbindRequest = [APPLICATION 2] NULL  (tag 0x42, length 0)
    // Server closes the connection — no reply is sent
    void Unbind()
    {
        _stream.Write(new byte[] { 0x42, 0x00 }, 0, 2);
        Console.WriteLine("[+] UnbindRequest sent.");
    }

    //  SEND

    // Wrap protocolOp in an LDAPMessage SEQUENCE { messageID, op }
    void Send(byte[] protocolOp)
    {
        byte[] msg = EncSeq(Concat(EncInt(_msgId++), protocolOp));
        _stream.Write(msg, 0, msg.Length);
        _stream.Flush();
    }
    //  READ & PARSE RESPONSES

    // Read one complete LDAPMessage TLV from the stream
    byte[] ReadMsg()
    {
        int tag    = _stream.ReadByte();
        if (tag == -1) throw new Exception("Server closed the connection.");

        int length = ReadLength();
        byte[] value = ReadExactly(length);

        // Re-assemble: tag + encoded length + value
        byte[] lenEnc = EncLen(length);
        byte[] full   = new byte[1 + lenEnc.Length + length];
        full[0] = (byte)tag;
        Buffer.BlockCopy(lenEnc, 0, full, 1,               lenEnc.Length);
        Buffer.BlockCopy(value,  0, full, 1 + lenEnc.Length, length);
        return full;
    }

    // BER length decoding: short form (< 0x80) or long form (multi-byte)
    int ReadLength()
    {
        int first = _stream.ReadByte();
        if (first < 0x80) return first;
        int numBytes = first & 0x7F;
        int len = 0;
        for (int i = 0; i < numBytes; i++)
            len = (len << 8) | _stream.ReadByte();
        return len;
    }

    // Read exactly n bytes even if TCP delivers them in chunks
    byte[] ReadExactly(int n)
    {
        byte[] buf  = new byte[n];
        int offset  = 0;
        while (offset < n)
        {
            int got = _stream.Read(buf, offset, n - offset);
            if (got == 0) throw new Exception($"Stream ended early ({n - offset} bytes missing).");
            offset += got;
        }
        return buf;
    }

    // Extract the LDAP result code (ENUMERATED) from a BindResponse / SearchResultDone
    // Layout: SEQUENCE { INTEGER(msgId), [APP n] { ENUMERATED(code), ... } }
    int ParseResultCode(byte[] msg)
    {
        int pos = SkipHdr(msg, 0);   // past outer SEQUENCE
        pos     = SkipTLV(msg, pos); // past messageID
        pos     = SkipHdr(msg, pos); // past APPLICATION header → at ENUMERATED 0x0A
        int lb  = BerLenBytes(msg, pos + 1);
        return msg[pos + 1 + lb] & 0xFF;
    }

    // Read all SearchResultEntry (0x64) messages until SearchResultDone (0x65)
    string? CollectResults()
    {
        string? found = null;

        while (true)
        {
            byte[] msg = ReadMsg();
            int pos    = SkipHdr(msg, 0);   // past outer SEQUENCE
            pos        = SkipTLV(msg, pos); // past messageID
            int appTag = msg[pos] & 0xFF;

            if (appTag == 0x64)                          // SearchResultEntry
            {
                string val = ParseEntry(msg, pos);
                if (val != null && found == null) found = val;
            }
            else if (appTag == 0x65) break;              // SearchResultDone → stop
            // 0x73 = SearchResultReference (referral) → ignored
        }

        return found;
    }

    // Extract ATTR_SPEED from a SearchResultEntry
    // Entry layout: [APP 4] { objectName (DN), PartialAttributeList }
    // Each attribute: SEQUENCE { type OCTET STRING, vals SET OF OCTET STRING }
    string? ParseEntry(byte[] msg, int entryPos)
    {
        int pos = SkipHdr(msg, entryPos); // past [APP 4] header → objectName
        pos     = SkipTLV(msg, pos);      // past objectName (DN) → attribute list SEQUENCE
        pos     = SkipHdr(msg, pos);      // past list SEQUENCE header → first attribute

        while (pos < msg.Length && (msg[pos] & 0xFF) == 0x30) // each attribute is a SEQUENCE
        {
            int cntLen   = BerVal(msg, pos + 1);
            int hdrLen   = 1 + BerLenBytes(msg, pos + 1);
            int attrEnd  = pos + hdrLen + cntLen;

            int inner    = pos + hdrLen;               // → type OCTET STRING

            int typeLen  = BerVal(msg, inner + 1);
            int typeHdr  = 1 + BerLenBytes(msg, inner + 1);
            string aType = Encoding.UTF8.GetString(msg, inner + typeHdr, typeLen);

            inner       += typeHdr + typeLen;          // → SET OF values

            if (aType.Equals(ATTR_SPEED, StringComparison.OrdinalIgnoreCase))
            {
                int valInner = SkipHdr(msg, inner);    // past SET header → first OCTET STRING
                int valLen   = BerVal(msg, valInner + 1);
                int valHdr   = 1 + BerLenBytes(msg, valInner + 1);
                return Encoding.UTF8.GetString(msg, valInner + valHdr, valLen);
            }

            pos = attrEnd; // next attribute
        }

        return null;
    }
    //  BER ENCODING

    // SEQUENCE — universal constructed — tag 0x30
    byte[] EncSeq(byte[] content) => EncTLV(0x30, content);

    // APPLICATION constructed — 0x60 | n  (e.g. 0x60=Bind, 0x63=Search)
    byte[] EncApp(int n, byte[] content) => EncTLV(0x60 | n, content);

    // OCTET STRING — universal primitive — tag 0x04
    byte[] EncStr(string s) => EncTLV(0x04, Encoding.UTF8.GetBytes(s));

    // INTEGER — tag 0x02, one-byte value (works for 0–127)
    byte[] EncInt(int v) => new byte[] { 0x02, 0x01, (byte)v };

    // ENUMERATED — tag 0x0A, one-byte value
    byte[] EncEnum(int v) => new byte[] { 0x0A, 0x01, (byte)v };

    // BOOLEAN — tag 0x01  (BER: FALSE=0x00, TRUE=0xFF)
    byte[] EncBool(bool v) => new byte[] { 0x01, 0x01, v ? (byte)0xFF : (byte)0x00 };

    // Context-specific primitive [n] — tag 0x80|n  (used for simple password)
    byte[] EncCtxPrim(int n, byte[] content) => EncTLV(0x80 | n, content);

    // Equality filter [3] constructed = 0xA3
    // RFC 4511: equalityMatch [3] { attributeDesc, assertionValue }
    byte[] EncEqFilter(string attr, string val)
        => EncTLV(0xA3, Concat(EncStr(attr), EncStr(val)));

    // SEQUENCE OF OCTET STRING — lists attributes to return in search results
    byte[] EncAttrList(params string[] attrs)
    {
        byte[] content = new byte[0];
        foreach (var a in attrs) content = Concat(content, EncStr(a));
        return EncSeq(content);
    }

    // Core TLV builder: tag (1 byte) + BER length + value bytes
    byte[] EncTLV(int tag, byte[] value)
    {
        byte[] lenBytes = EncLen(value.Length);
        byte[] result   = new byte[1 + lenBytes.Length + value.Length];
        result[0] = (byte)tag;
        Buffer.BlockCopy(lenBytes, 0, result, 1,                   lenBytes.Length);
        Buffer.BlockCopy(value,    0, result, 1 + lenBytes.Length, value.Length);
        return result;
    }

    // BER length encoding: 1 byte if < 128, else 0x81/0x82 + length bytes
    byte[] EncLen(int len)
    {
        if (len < 0x80)  return new byte[] { (byte)len };
        if (len < 0x100) return new byte[] { 0x81, (byte)len };
        return new byte[] { 0x82, (byte)(len >> 8), (byte)(len & 0xFF) };
    }
    //  BER PARSING HELPERS

    // Decode length value at msg[pos] (first byte of the length field)
    int BerVal(byte[] msg, int pos)
    {
        int first = msg[pos] & 0xFF;
        if (first < 0x80) return first;
        int n = first & 0x7F, len = 0;
        for (int i = 0; i < n; i++) len = (len << 8) | (msg[pos + 1 + i] & 0xFF);
        return len;
    }

    // How many bytes does the length field occupy at msg[pos]?
    int BerLenBytes(byte[] msg, int pos)
        => (msg[pos] & 0xFF) < 0x80 ? 1 : 1 + (msg[pos] & 0x7F);

    // Return index of VALUE (skips tag byte + length field)
    int SkipHdr(byte[] msg, int pos)
    {
        pos++;                         // skip tag
        pos += BerLenBytes(msg, pos);  // skip length
        return pos;
    }

    // Return index immediately after the entire TLV (advances to next sibling)
    int SkipTLV(byte[] msg, int pos)
    {
        pos++;
        int lb = BerLenBytes(msg, pos);
        return pos + lb + BerVal(msg, pos);
    }

    //  UTILITY

    // Concatenate any number of byte arrays into one
    byte[] Concat(params byte[][] arrays)
    {
        int total = 0;
        foreach (var a in arrays) total += a.Length;
        byte[] result = new byte[total];
        int offset = 0;
        foreach (var a in arrays)
        {
            Buffer.BlockCopy(a, 0, result, offset, a.Length);
            offset += a.Length;
        }
        return result;
    }
}