using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Helper.DBHelper
{
    public class DBCon
    {
        //C:\API\elitesync
        //https://testing.esnep.com/elitesync

        //public static string MainString = "Server=WIN-4FE2OU3D5GQ\SQLEXPRESS;Database=EasySchoolNew;user id=sa;password=sa@123;MultipleActiveResultSets=true;";
        public static string MainString = "Server=WIN-PLO3PGFAQN8\\SQLEXPRESS;Database=ZKTEcoAttendance;user id=sa;password=sa@123;MultipleActiveResultSets=true;Encrypt=false;";

        //public static string ConnectionString= "Server=WIN-PLO3PGFAQN8\\SQLEXPRESS;Database=ZKTEcoAttendance;user id=sa;password=sa@123;MultipleActiveResultSets=true;Encrypt=false;";
        public static string ConnectionString = "Server=DESKTOP-TRLUODL; Database=Attendance; Trusted_Connection=True; TrustServerCertificate=True;";

        public static string MainConnectionString(string sname, string dbname, string uid, string upwd)
        {
            string conn = "Server=" + sname + ";Database=" + dbname + ";user id=" + uid + "; password=" + upwd + "; MultipleActiveResultSets=true;Encrypt=false";
            return conn;
        }
    }
}
