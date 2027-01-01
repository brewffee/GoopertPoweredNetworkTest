#if DEBUG
using System;
using System.Reflection;
using System.Text;

namespace gpnt.scripts.debug {
    public static class Inspector {
        public static string _Inspect(this object obj) {
            if (obj == null) return "null";
            
            Type type = obj.GetType();
            StringBuilder output = new();
            output.AppendLine(type.FullName);
            
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            foreach (FieldInfo field in type.GetFields(flags)) {
                output.AppendLine($"{field.Name}: {field.GetValue(obj)?.ToString() ?? "null"}");
            }

            foreach (PropertyInfo property in type.GetProperties(flags)) {
                if (property.GetIndexParameters().Length > 0) continue;

                MethodInfo method = property.GetGetMethod(true);
                if (method == null) continue;

                try {
                    output.AppendLine($"{property.Name}: {method.Invoke(obj, null)?.ToString() ?? "null"}");
                } catch (Exception e) {
                    output.AppendLine($"{property.Name}: (error) {e.GetBaseException().Message}");
                }
            }
            
            return output.ToString();
        }
    }
}
#endif