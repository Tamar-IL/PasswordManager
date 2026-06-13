using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MyProject.Common.Security
{
    /// <summary>
    /// ספק מפתחות חוצה-פלטפורמות (Linux/Windows/macOS).
    /// מחליף את FileBasedSecureKeyProvider שהיה תלוי ב-DPAPI של Windows בלבד
    /// ולכן קרס בסביבות ענן (Railway/Render) הרצות על Linux.
    ///
    /// מקור המפתחות (לפי סדר עדיפות):
    ///   1. משתני סביבה Base64 (Security:MasterKeyBase64 / Security:InitMatrixBase64) - מומלץ בפרודקשן,
    ///      כך המפתחות יציבים בין פריסות ולא הולכים לאיבוד בכל restart בדיסק הזמני.
    ///   2. קבצים בתיקייה כתיבה (Security:SecureDirectory) - אם קיימים.
    ///   3. יצירה חדשה ושמירה לקובץ - כברירת מחדל בהרצה ראשונה.
    /// </summary>
    public class CrossPlatformSecureKeyProvider : ISecureKeyProvider
    {
        private readonly MySetting _settings;
        private readonly IConfiguration _configuration;
        private readonly ILogger<CrossPlatformSecureKeyProvider> _logger;
        private readonly string _secureKeyDirectory;
        private const string MasterKeyFileName = "master.key";
        private const string InitMatrixFileName = "init_matrix.key";

        public CrossPlatformSecureKeyProvider(
            IOptions<MySetting> settings,
            IConfiguration configuration,
            ILogger<CrossPlatformSecureKeyProvider> logger)
        {
            _settings = settings?.Value ?? throw new ArgumentNullException(nameof(settings));
            _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));

            _secureKeyDirectory = GetSecureDirectory();
            Directory.CreateDirectory(_secureKeyDirectory);

            _logger.LogInformation("ספק מפתחות חוצה-פלטפורמות הופעל. מיקום: {Directory}", _secureKeyDirectory);
        }

        public byte[] GetMasterKey()
        {
            // 1. משתנה סביבה
            var fromEnv = _configuration["Security:MasterKeyBase64"];
            if (!string.IsNullOrWhiteSpace(fromEnv))
            {
                return Convert.FromBase64String(fromEnv);
            }

            // 2/3. קובץ
            string keyPath = Path.Combine(_secureKeyDirectory, MasterKeyFileName);
            if (File.Exists(keyPath))
            {
                return File.ReadAllBytes(keyPath);
            }

            _logger.LogWarning("מפתח ראשי לא נמצא. יוצר מפתח חדש ושומר לקובץ");
            return CreateNewMasterKey(keyPath);
        }

        public int[,] GetInitializationMatrix()
        {
            // 1. משתנה סביבה
            var fromEnv = _configuration["Security:InitMatrixBase64"];
            if (!string.IsNullOrWhiteSpace(fromEnv))
            {
                return DeserializeMatrix(Convert.FromBase64String(fromEnv));
            }

            // 2/3. קובץ
            string matrixPath = Path.Combine(_secureKeyDirectory, InitMatrixFileName);
            if (File.Exists(matrixPath))
            {
                return DeserializeMatrix(File.ReadAllBytes(matrixPath));
            }

            _logger.LogWarning("מטריצת אתחול לא נמצאה. יוצרת מטריצה חדשה ושומרת לקובץ");
            return CreateNewInitializationMatrix(matrixPath);
        }

        public void RegenerateMasterKey()
        {
            _logger.LogWarning("יצירת מפתח ראשי חדש");
            string keyPath = Path.Combine(_secureKeyDirectory, MasterKeyFileName);
            string matrixPath = Path.Combine(_secureKeyDirectory, InitMatrixFileName);

            if (File.Exists(keyPath)) File.Delete(keyPath);
            if (File.Exists(matrixPath)) File.Delete(matrixPath);

            CreateNewMasterKey(keyPath);
            CreateNewInitializationMatrix(matrixPath);
            _logger.LogInformation("מפתח ראשי חדש נוצר בהצלחה");
        }

        public bool KeyExists()
        {
            if (!string.IsNullOrWhiteSpace(_configuration["Security:MasterKeyBase64"]))
                return true;
            return File.Exists(Path.Combine(_secureKeyDirectory, MasterKeyFileName));
        }

        private byte[] CreateNewMasterKey(string keyPath)
        {
            byte[] masterKey = RandomNumberGenerator.GetBytes(_settings.keySize);
            File.WriteAllBytes(keyPath, masterKey);
            _logger.LogInformation("מפתח ראשי חדש נוצר ונשמר ({Length} בתים)", masterKey.Length);
            _logger.LogWarning("לשמירת המפתח יציב בין פריסות, הגדר משתנה סביבה Security__MasterKeyBase64");
            return masterKey;
        }

        private int[,] CreateNewInitializationMatrix(string matrixPath)
        {
            int size = _settings.graphOrder;
            int[,] matrix = new int[size, size];

            byte[] randomData = RandomNumberGenerator.GetBytes(size * size * sizeof(int));
            int index = 0;
            for (int i = 0; i < size; i++)
            {
                for (int j = 0; j < size; j++)
                {
                    matrix[i, j] = Math.Abs(BitConverter.ToInt32(randomData, index)) % 256;
                    index += sizeof(int);
                }
            }

            File.WriteAllBytes(matrixPath, SerializeMatrix(matrix));
            _logger.LogInformation("מטריצת אתחול חדשה נוצרה ונשמרה");
            _logger.LogWarning("לשמירת המטריצה יציבה בין פריסות, הגדר משתנה סביבה Security__InitMatrixBase64");
            return matrix;
        }

        private string GetSecureDirectory()
        {
            // מאפשר התאמה אישית; ברירת מחדל - תיקייה כתיבה ליד הקבצים הבינאריים (עובד על Linux)
            var configured = _configuration["Security:SecureDirectory"];
            if (!string.IsNullOrWhiteSpace(configured))
            {
                return Path.IsPathRooted(configured)
                    ? configured
                    : Path.Combine(AppContext.BaseDirectory, configured);
            }
            return Path.Combine(AppContext.BaseDirectory, "SecureKeys");
        }

        private byte[] SerializeMatrix(int[,] matrix)
        {
            int rows = matrix.GetLength(0);
            int cols = matrix.GetLength(1);
            using var ms = new MemoryStream();
            using var writer = new BinaryWriter(ms);
            writer.Write(rows);
            writer.Write(cols);
            for (int i = 0; i < rows; i++)
                for (int j = 0; j < cols; j++)
                    writer.Write(matrix[i, j]);
            return ms.ToArray();
        }

        private int[,] DeserializeMatrix(byte[] data)
        {
            using var ms = new MemoryStream(data);
            using var reader = new BinaryReader(ms);
            int rows = reader.ReadInt32();
            int cols = reader.ReadInt32();
            int[,] matrix = new int[rows, cols];
            for (int i = 0; i < rows; i++)
                for (int j = 0; j < cols; j++)
                    matrix[i, j] = reader.ReadInt32();
            return matrix;
        }
    }
}
