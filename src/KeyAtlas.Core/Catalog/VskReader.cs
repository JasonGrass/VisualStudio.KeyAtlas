using System;
using System.Collections.Generic;
using System.IO;

namespace KeyAtlas.Core;

/// <summary>只读解析已验证结构的 VSK 差异。无法识别的版本不参与合并，绝不写回 VSK。</summary>
internal static class VskReader
{
    internal static IEnumerable<Change> Read(byte[] bytes, Func<Guid, int, string> resolve)
    {
        const int header = 12;
        const int record = 61;
        if (bytes.Length < header || BitConverter.ToUInt32(bytes, 0) != 0x20070612
            || BitConverter.ToInt32(bytes, 4) != 0 || (bytes.Length - header) % record != 0
            || BitConverter.ToInt32(bytes, 8) != (bytes.Length - header) / record)
            throw new InvalidDataException();

        using var reader = new BinaryReader(new MemoryStream(bytes, writable: false));
        reader.BaseStream.Position = header;
        while (reader.BaseStream.Position < bytes.Length)
        {
            var group = new Guid(reader.ReadBytes(16));
            int id = reader.ReadInt32();
            var scope = new Guid(reader.ReadBytes(16));
            reader.ReadBytes(16);
            string first = Stroke(reader.ReadByte(), reader.ReadByte());
            byte secondKey = reader.ReadByte();
            string second = Stroke(secondKey, reader.ReadByte());
            int remove = reader.ReadByte();
            if (remove > 1 || reader.ReadUInt32() != 0x1000) throw new InvalidDataException();
            if (first == null || (secondKey != 0 && second == null)) continue;
            string name = resolve(group, id);
            if (string.IsNullOrEmpty(name)) continue;
            string area = scope.ToString("D") switch
            {
                "5efc7975-14bc-11cf-9b2b-00aa00573819" => Shortcut.Global,
                "8b382828-6202-11d1-8870-0000f87579d2" => "Text Editor",
                "e9b8485c-1217-4277-9ed6-c825a5ac1968" => "XAML Designer",
                "3ae79031-e1bc-11d0-8f78-00a0c9110057" => "Solution Explorer",
                _ => scope.ToString("B")
            };
            yield return new Change(name, secondKey == 0 ? first : first + ", " + second, area, remove == 1);
        }
    }

    private static string Stroke(byte vk, byte mods)
    {
        if (mods > 7) return null;
        string key = vk switch
        {
            >= 48 and <= 57 or >= 65 and <= 90 => ((char)vk).ToString(),
            >= 112 and <= 135 => "F" + (vk - 111),
            8 => "Bkspce", 9 => "Tab", 13 => "Enter", 27 => "Esc", 32 => "Space",
            33 => "PgUp", 34 => "PgDn", 35 => "End", 36 => "Home", 45 => "Ins", 46 => "Del",
            37 => "Left Arrow", 38 => "Up Arrow", 39 => "Right Arrow", 40 => "Down Arrow",
            186 => ";", 187 => "=", 188 => ",", 189 => "-", 190 => ".", 191 => "/", 192 => "\u0060",
            219 => "[", 220 => "\\", 221 => "]", 222 => "'", _ => null
        };
        return key == null ? null : ((mods & 4) != 0 ? "Ctrl+" : "") + ((mods & 2) != 0 ? "Shift+" : "")
            + ((mods & 1) != 0 ? "Alt+" : "") + key;
    }
}
