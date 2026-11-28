using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Xml;

namespace QuickTodo
{
    [DataContract]
    internal sealed class TodoItem
    {
        [DataMember(IsRequired = true)]
        public string Title { get; set; }

        [DataMember]
        public string Note { get; set; }

        [DataMember]
        public bool Completed { get; set; }
    }

    internal sealed class TodoStore
    {
        private readonly string filePath;
        private readonly DataContractJsonSerializer serializer =
            new DataContractJsonSerializer(typeof(List<TodoItem>));

        public TodoStore(string filePath)
        {
            this.filePath = Path.GetFullPath(filePath);
        }

        public List<TodoItem> Load()
        {
            FileStream stream;
            try
            {
                stream = File.Open(filePath, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            }
            catch (FileNotFoundException)
            {
                return new List<TodoItem>();
            }
            catch (DirectoryNotFoundException)
            {
                return new List<TodoItem>();
            }

            using (stream)
            using (var reader = JsonReaderWriterFactory.CreateJsonReader(stream, XmlDictionaryReaderQuotas.Max))
            {
                reader.MoveToContent();
                if (reader.GetAttribute("type") != "array")
                    throw new SerializationException("待办数据必须是一个列表。");

                var items = (List<TodoItem>)serializer.ReadObject(reader);
                ValidateItems(items);
                foreach (var item in items)
                    item.Note = item.Note ?? string.Empty;

                return items;
            }
        }

        public void Save(List<TodoItem> items)
        {
            ValidateItems(items);

            var directory = Path.GetDirectoryName(filePath);
            Directory.CreateDirectory(directory);
            var temporaryPath = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
            bool temporaryFileCreated = false;

            try
            {
                using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write))
                {
                    temporaryFileCreated = true;
                    serializer.WriteObject(stream, items);
                    stream.Flush(true);
                }

                if (File.Exists(filePath))
                    File.Replace(temporaryPath, filePath, null);
                else
                    File.Move(temporaryPath, filePath);

                temporaryFileCreated = false;
            }
            finally
            {
                if (temporaryFileCreated)
                    TryDeleteTemporaryFile(temporaryPath);
            }
        }

        private static void ValidateItems(List<TodoItem> items)
        {
            if (items == null)
                throw new SerializationException("缺少待办列表。");

            foreach (var item in items)
            {
                if (item == null || string.IsNullOrWhiteSpace(item.Title))
                    throw new SerializationException("有一条待办缺少标题。");
            }
        }

        private static void TryDeleteTemporaryFile(string path)
        {
            try
            {
                File.Delete(path);
            }
            catch (IOException)
            {
                // Preserve the original save error.
            }
            catch (UnauthorizedAccessException)
            {
                // Preserve the original save error.
            }
        }
    }
}
