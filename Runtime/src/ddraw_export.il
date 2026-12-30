// 32-bit x86 DirectDraw proxy export shim (compiled via ilasm.exe /dll)
// Loads companion DdrawProxyImpl.dll from the same directory via Assembly.LoadFrom
// (avoids in-memory Assembly.Load(byte[]) which triggers amsi.dll under Win11 ARM64 WoW64).
.assembly extern mscorlib {}
.assembly ddraw
{
  .ver 1:0:1:0
}
.module ddraw.dll
.imagebase 0x10000000
.corflags 0x00000002 // COMIMAGE_FLAGS_32BITREQUIRED

.vtfixup [1] int32 fromunmanaged at VT_01
.data VT_01 = int32(0)

.class public auto ansi beforefieldinit DdrawExport extends [mscorlib]System.Object
{
  .field private static object s_lock
  .field private static class [mscorlib]System.Reflection.MethodInfo s_ddcMethod

  .method private hidebysig specialname rtspecialname static void .cctor() cil managed
  {
    .maxstack 2
    newobj instance void [mscorlib]System.Object::.ctor()
    stsfld object DdrawExport::s_lock
    ret
  }

  .method private hidebysig static void TryLogError(string msg) cil managed
  {
    .maxstack 4
    .locals init ([0] string path)
    .try
    {
      ldtoken DdrawExport
      call class [mscorlib]System.Type [mscorlib]System.Type::GetTypeFromHandle(valuetype [mscorlib]System.RuntimeTypeHandle)
      callvirt instance class [mscorlib]System.Reflection.Assembly [mscorlib]System.Type::get_Assembly()
      callvirt instance string [mscorlib]System.Reflection.Assembly::get_Location()
      call string [mscorlib]System.IO.Path::GetDirectoryName(string)
      ldstr "ddraw_bootstrap_error.log"
      call string [mscorlib]System.IO.Path::Combine(string, string)
      stloc.0
      ldloc.0
      ldarg.0
      call string [mscorlib]System.Environment::get_NewLine()
      call string [mscorlib]System.String::Concat(string, string)
      call void [mscorlib]System.IO.File::AppendAllText(string, string)
      leave.s DONE
    }
    catch [mscorlib]System.Object
    {
      pop
      leave.s DONE
    }
  DONE:
    ret
  }

  .method private hidebysig static void EnsureLoaded() cil managed
  {
    .maxstack 4
    .locals init (
      [0] bool taken,
      [1] string path,
      [2] class [mscorlib]System.Reflection.Assembly asm,
      [3] class [mscorlib]System.Type t
    )
    ldsfld class [mscorlib]System.Reflection.MethodInfo DdrawExport::s_ddcMethod
    brtrue READY

    ldc.i4.0
    stloc.0
    .try
    {
      ldsfld object DdrawExport::s_lock
      ldloca.s taken
      call void [mscorlib]System.Threading.Monitor::Enter(object, bool&)

      ldsfld class [mscorlib]System.Reflection.MethodInfo DdrawExport::s_ddcMethod
      brtrue LEAVE_LOCK

      ldtoken DdrawExport
      call class [mscorlib]System.Type [mscorlib]System.Type::GetTypeFromHandle(valuetype [mscorlib]System.RuntimeTypeHandle)
      callvirt instance class [mscorlib]System.Reflection.Assembly [mscorlib]System.Type::get_Assembly()
      callvirt instance string [mscorlib]System.Reflection.Assembly::get_Location()
      call string [mscorlib]System.IO.Path::GetDirectoryName(string)
      ldstr "DdrawProxyImpl.dll"
      call string [mscorlib]System.IO.Path::Combine(string, string)
      stloc.1

      ldloc.1
      call class [mscorlib]System.Reflection.Assembly [mscorlib]System.Reflection.Assembly::LoadFrom(string)
      stloc.2

      ldloc.2
      ldstr "Lord2Patch.DdrawProxy"
      ldc.i4.1
      callvirt instance class [mscorlib]System.Type [mscorlib]System.Reflection.Assembly::GetType(string, bool)
      stloc.3

      ldloc.3
      ldstr "DirectDrawCreate"
      callvirt instance class [mscorlib]System.Reflection.MethodInfo [mscorlib]System.Type::GetMethod(string)
      stsfld class [mscorlib]System.Reflection.MethodInfo DdrawExport::s_ddcMethod

    LEAVE_LOCK:
      leave READY
    }
    finally
    {
      ldloc.0
      brfalse.s END_FIN
      ldsfld object DdrawExport::s_lock
      call void [mscorlib]System.Threading.Monitor::Exit(object)
    END_FIN:
      endfinally
    }
  READY:
    ret
  }

  .method public hidebysig static int32 modopt([mscorlib]System.Runtime.CompilerServices.CallConvStdcall)
    DirectDrawCreate(native int lpGUID, native int lplpDD, native int pUnkOuter) cil managed
  {
    .vtentry 1 : 1
    .export [1] as DirectDrawCreate
    .maxstack 5
    .locals init (
      [0] object[] args,
      [1] int32 hr,
      [2] class [mscorlib]System.Exception ex
    )
    .try
    {
      call void DdrawExport::EnsureLoaded()
      ldc.i4.3
      newarr [mscorlib]System.Object
      stloc.0
      ldloc.0
      ldc.i4.0
      ldarg.0
      box [mscorlib]System.IntPtr
      stelem.ref
      ldloc.0
      ldc.i4.1
      ldarg.1
      box [mscorlib]System.IntPtr
      stelem.ref
      ldloc.0
      ldc.i4.2
      ldarg.2
      box [mscorlib]System.IntPtr
      stelem.ref
      ldsfld class [mscorlib]System.Reflection.MethodInfo DdrawExport::s_ddcMethod
      ldnull
      ldloc.0
      callvirt instance object [mscorlib]System.Reflection.MethodBase::Invoke(object, object[])
      unbox.any [mscorlib]System.Int32
      stloc.1
      leave RET_OK
    }
    catch [mscorlib]System.Exception
    {
      stloc.2
      ldloc.2
      callvirt instance string [mscorlib]System.Object::ToString()
      call void DdrawExport::TryLogError(string)
      ldc.i4 0x80004005 // E_FAIL
      stloc.1
      leave RET_OK
    }
  RET_OK:
    ldloc.1
    ret
  }
}
