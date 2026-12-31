using System.Collections.Generic;

// Stand-in for the WinRT type Shared/ uses as its message container.
namespace Windows.Foundation.Collections
{
    public sealed class ValueSet : Dictionary<string, object>
    {
    }
}
