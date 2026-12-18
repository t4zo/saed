using System.Collections.Generic;

namespace SAED.Web.Options
{
    public class UserOptions
    {
        public string UserName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string? Password { get; set; }
        public ICollection<string> Roles { get; set; } = new List<string>();
    }
}