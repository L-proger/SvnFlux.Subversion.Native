namespace SvnFlux.Subversion.Interop;

// The x86-64 System V ABI defines va_list as an array of one of these records.
// Clang supplies the tag as a builtin, so it has no public header to traverse.
public unsafe struct __va_list_tag {
    public uint gp_offset;
    public uint fp_offset;
    public void* overflow_arg_area;
    public void* reg_save_area;
}
