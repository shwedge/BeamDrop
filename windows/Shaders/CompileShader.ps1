param(
    [string]$HlslPath = (Join-Path $PSScriptRoot "PrismaticWave.hlsl"),
    [string]$OutputPsPath = (Join-Path $PSScriptRoot "PrismaticWave.ps")
)

$ErrorActionPreference = "Stop"

if (!(Test-Path $HlslPath)) {
    throw "HLSL source not found: $HlslPath"
}

$compilerCode = @"
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

public static class HlslShaderCompiler
{
    [ComImport, Guid("8BA5FB08-5195-40e2-AC58-0D989C3A0102"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ID3DBlob
    {
        [PreserveSig] IntPtr GetBufferPointer();
        [PreserveSig] IntPtr GetBufferSize();
    }

    [DllImport("D3DCompiler_47.dll", CallingConvention = CallingConvention.Winapi, CharSet = CharSet.Ansi)]
    private static extern int D3DCompile(
        [In] byte[] pSrcData,
        IntPtr SrcDataSize,
        string pSourceName,
        IntPtr pDefines,
        IntPtr pInclude,
        string pEntrypoint,
        string pTarget,
        uint Flags1,
        uint Flags2,
        out ID3DBlob ppCode,
        out ID3DBlob ppErrorMsgs);

    public static void Compile(string inputPath, string outputPath)
    {
        byte[] srcBytes = File.ReadAllBytes(inputPath);
        ID3DBlob codeBlob = null;
        ID3DBlob errBlob = null;
        // D3DCOMPILE_OPTIMIZATION_LEVEL3 = (1 << 15) = 0x8000
        int hr = D3DCompile(srcBytes, (IntPtr)srcBytes.Length, Path.GetFileName(inputPath), IntPtr.Zero, IntPtr.Zero, "main", "ps_3_0", 0x8000, 0, out codeBlob, out errBlob);
        if (hr != 0 || codeBlob == null)
        {
            string err = "Unknown D3DCompile error 0x" + hr.ToString("X8");
            if (errBlob != null)
            {
                int sz = errBlob.GetBufferSize().ToInt32();
                if (sz > 0)
                {
                    byte[] eb = new byte[sz];
                    Marshal.Copy(errBlob.GetBufferPointer(), eb, 0, sz);
                    err = Encoding.ASCII.GetString(eb);
                }
                Marshal.ReleaseComObject(errBlob);
            }
            throw new InvalidOperationException("HLSL compilation failed: " + err);
        }

        int codeLen = codeBlob.GetBufferSize().ToInt32();
        byte[] bytecode = new byte[codeLen];
        Marshal.Copy(codeBlob.GetBufferPointer(), bytecode, 0, codeLen);
        File.WriteAllBytes(outputPath, bytecode);

        Marshal.ReleaseComObject(codeBlob);
        if (errBlob != null) Marshal.ReleaseComObject(errBlob);
    }
}
"@

Add-Type -TypeDefinition $compilerCode -Language CSharp
[HlslShaderCompiler]::Compile($HlslPath, $OutputPsPath)

$fi = Get-Item $OutputPsPath
Write-Host "[Shader] Compiled PrismaticWave.hlsl -> PrismaticWave.ps ($($fi.Length) bytes, profile ps_3_0)"
