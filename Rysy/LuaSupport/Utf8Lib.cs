using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace Rysy.LuaSupport;

// https://github.com/love2d/love/blob/5670df13b6980afd025cd7e7d442a24499bf86a7/src/libraries/lua53/lutf8lib.c
internal static class Utf8Lib {
    /*
static struct luaL_Reg funcs[] = {
  {"offset", byteoffset},
  {"codepoint", codepoint},
  {"char", utfchar},
  {"len", utflen},
  {"codes", iter_codes},
  /* placeholders * /
  {"charpattern", NULL},
  {NULL, NULL}
};
     */

    public static unsafe void Register(Lua lua) {
        lua.Register("__RYSY_utf8_load"u8, &CreateLib);
    }


    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int Len(Lua lua) {
        var str = lua.DangerousToStringIntoUtf8InLuaMemory(1);
        
        lua.PushInteger(Encoding.UTF8.GetCharCount(str));
        return 1;
    }

    private static int u_posrelat (int pos, int len) {
        if (pos >= 0) return pos;
        if (0u - pos > len) return 0;
        return len + pos + 1;
    }

    private static bool iscont(byte p) {
        return (p & 0xC0) == 0x80;
    }
    
    
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int Offset(Lua lua) {
        var s = lua.DangerousToStringIntoUtf8InLuaMemory(1);
        var n = lua.ToInteger(2);

        var len = s.Length;
        var posi = (n >= 0) ? 1 : len + 1;
        posi = u_posrelat((int)lua.OptInteger(3, posi), len);
        lua.ArgCheck(1 <= posi && --posi <= len, 3, "position out of range");
        if (n == 0) {
            /* find beginning of current byte sequence */
            while (posi > 0 && iscont(s[posi])) posi--;
        }
        else {
            if (iscont(s[posi]))
                lua.Error("initial position is a continuation byte");
            if (n < 0) {
                while (n < 0 && posi > 0) {  /* move back */
                    do {  /* find beginning of previous character */
                        posi--;
                    } while (posi > 0 && iscont(s[posi]));
                    n++;
                }
            }
            else {
                n--;  /* do not move for 1st character */
                while (n > 0 && posi < len) {
                    do {  /* find beginning of next character */
                        posi++;
                    } while (iscont(s[posi]));  /* (cannot pass final '\0') */
                    n--;
                }
            }
        }
        
        if (n == 0)  /* did it find given character? */
            lua.PushInteger(posi + 1);
        else  /* no such character */
            lua.PushNil();
        return 1;
    }

    private static unsafe char* utf8_decode (char* o, int *val) {
        ReadOnlySpan<int> limits = [0xFF, 0x7F, 0x7FF, 0xFFFF];
        char* s = o;
        int c = s[0];
        int res = 0;  /* final result */
        if (c < 0x80)  /* ascii? */
            res = c;
        else {
            int count = 0;  /* to count number of continuation bytes */
            while ((c & 0x40) != 0) {  /* still have continuation bytes? */
                int cc = s[++count];  /* read next byte */
                if ((cc & 0xC0) != 0x80)  /* not a continuation byte? */
                    return null;  /* invalid byte sequence */
                res = (res << 6) | (cc & 0x3F);  /* add lower 6 bits from cont. byte */
                c <<= 1;  /* to test next bit */
            }
            res |= ((c & 0x7F) << (count * 5));  /* add first byte */
            if (count > 3 || res > 0x10FFFF || res <= limits[count])
                return null;  /* invalid byte sequence */
            s += count;  /* skip continuation bytes read */
        }
        if (val != null) *val = res;
        return s + 1;  /* +1 to include first byte */
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int Codepoint(Lua L) {
        var s = L.CheckLString(1, out var len) ?? "";
        var posi = u_posrelat((int)L.OptInteger(2, 1), (int)len);
        var pose = u_posrelat((int)L.OptInteger(3, posi), (int)len);
        int n;
        L.ArgCheck(posi >= 1, 2, "out of range");
        L.ArgCheck(pose <= (int)len, 3, "out of range");
        if (posi > pose) return 0;  /* empty interval; return no values */
        n = pose -  posi + 1;
        if (posi + n <= pose)  /* (lua_Integer -> int) overflow? */
            return L.Error("string slice too long");
        L.CheckStack(n, "string slice too long");
        n = 0;
        unsafe {
            fixed (char* sPtrX = &s.AsSpan()[0]) {
                var sPtr = sPtrX;
                var se = sPtr + pose;
                for (sPtr += posi - 1; sPtr < se;) {
                    int code;
                    sPtr = utf8_decode(sPtr, &code);
                    if (sPtr == null)
                        return L.Error("invalid UTF-8 code");
                    L.PushInteger(code);
                    n++;
                }
            }
        }

        return n;
    }

    private const int UTF8BUFFSZ = 8;
    private const int MAXUNICODE = 0x10FFFF;
    
    /* taken from lobject.c */
    private static unsafe int utf8esc (char* buff, ulong x) {
        int n = 1;  /* number of bytes put in buffer (backwards) */
        //lua_assert(x <= 0x10FFFF);
        if (x < 0x80)  /* ascii? */
            buff[UTF8BUFFSZ - 1] = (char) x;
        else {  /* need continuation bytes */
            uint mfb = 0x3f;  /* maximum that fits in first byte */
            do {  /* add continuation bytes */
                buff[UTF8BUFFSZ - (n++)] = (char) (0x80 | (x & 0x3f));
                x >>= 6;  /* remove added bits */
                mfb >>= 1;  /* now there is one less bit available in first byte */
            } while (x > mfb);  /* still needs continuation byte? */
            buff[UTF8BUFFSZ - n] = (char) ((~mfb << 1) | x);  /* add first byte */
        }
        return n;
    }

    private static unsafe void pushutfchar(Lua L, int arg) {
        var code = L.CheckInteger(arg);
        L.ArgCheck(0 <= code && code <= MAXUNICODE, arg, "value out of range");

        /* the %U string format does not exist in lua 5.1 or 5.2, so we emulate it */
        /* (code from luaO_pushvfstring in lobject.c) */
        char* buff = stackalloc char[UTF8BUFFSZ];
        int l = utf8esc(buff, (ulong)code);
        L.PushBuffer(new ReadOnlySpan<byte>(buff + UTF8BUFFSZ - l, l));
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int utfchar (Lua L) {
        int n = L.GetTop();  /* number of arguments */
        if (n == 1)  /* optimize common case of single char */
            pushutfchar(L, 1);
        else {
            int i;
            LuaLBuffer b = default;
            LuaImports.luaL_buffinit(L, b);
            for (i = 1; i <= n; i++) {
                pushutfchar(L, i);
                LuaImports.luaL_addvalue(b);
            }
            LuaImports.luaL_pushresult(b);
        }
        return 1;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe int CreateLib(Lua lua) {
        lua.CreateTable(0, 5);
        var t = lua.GetTop();
        
        lua.PushCFunctionPtr(&Len);
        lua.SetField(t, "len");
        
        lua.PushCFunctionPtr(&Offset);
        lua.SetField(t, "offset");
        
        lua.PushCFunctionPtr(&Codepoint);
        lua.SetField(t, "codepoint");
        
        lua.PushCFunctionPtr(&utfchar);
        lua.SetField(t, "char");
        
        return 1;
    }
}