using System.Collections.Generic;
using CustomerVoice.Domain.Json;

namespace CustomerVoice.Domain.Variables
{
    /// <summary>Colonne <c>inet_invitation.inet_variables</c> : objet JSON plat, figé à la création de l'invitation.</summary>
    public static class InvitationVariables
    {
        public static string ToJson(IReadOnlyDictionary<string, string> v)
        {
            var w = new JsonWriter().BeginObject();
            if (v != null)
                foreach (var kv in v) w.Name(kv.Key).Value(kv.Value ?? "");
            return w.EndObject().ToString();
        }

        public static IReadOnlyDictionary<string, string> FromJson(string json)
        {
            var r = new Dictionary<string, string>();
            foreach (var kv in ResponseJson.Parse(json))
                r[kv.Key] = kv.Value.Texte ?? (kv.Value.Nombre.HasValue ? kv.Value.Nombre.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) : "");
            return r;
        }
    }
}
