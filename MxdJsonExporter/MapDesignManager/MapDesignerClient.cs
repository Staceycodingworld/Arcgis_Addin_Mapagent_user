using System;
using System.Net.Http;
using System.Text;
using Newtonsoft.Json;
using System.Threading.Tasks;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace MxdJsonExporter
{
    // 专门用于解析 AI 服务返回结果的数据结构
    public class AiAgentResponse
    {
        [JsonProperty("success")]
        public bool Success { get; set; }

        [JsonProperty("message")]
        public string Message { get; set; }

        [JsonProperty("content")]
        public string Content { get; set; }

        [JsonProperty("error_code")]
        public int ErrorCode { get; set; }
    }

    public class ChatStartRequest
    {
        [JsonProperty("session_id")]
        public string SessionId { get; set; }

        [JsonProperty("user_prompt")]
        public string UserPrompt { get; set; }

        [JsonProperty("llm_model")]
        public string LlmModel { get; set; }

        [JsonProperty("llm_url")]
        public string LlmUrl { get; set; }

        [JsonProperty("api_key")]
        public string ApiKey { get; set; }

        [JsonProperty("carto_style_json_str")]
        public string CartoStyleJsonStr { get; set; }

        [JsonProperty("layer_semantic_json_str")]
        public string LayerSemanticJsonStr { get; set; }
    }

    public class ChatContinueRequest
    {
        [JsonProperty("session_id")]
        public string SessionId { get; set; }

        [JsonProperty("user_prompt")]
        public string UserPrompt { get; set; }

        [JsonProperty("llm_model")]
        public string LlmModel { get; set; }

        [JsonProperty("llm_url")]
        public string LlmUrl { get; set; }

        [JsonProperty("api_key")]
        public string ApiKey { get; set; }       
    }

    //风格迁移：将数据模型类放在命名空间内或单独文件中
    public class StyleImageInfo
    {
        [JsonProperty("image_id")]
        public string ImageId { get; set; }
        [JsonProperty("style_name")]
        public string StyleName { get; set; }
        [JsonProperty("thumbnail_url")]
        public string ThumbnailUrl { get; set; }
        [JsonProperty("preview_url")]
        public string PreviewUrl { get; set; }
        [JsonProperty("category")]
        public List<string> Category { get; set; }
        [JsonProperty("map_region")]
        public string MapRegion { get; set; }
        [JsonProperty("map_scene")]
        public List<string> MapScene { get; set; }
        [JsonProperty("map_dimension")]
        public string MapDimension { get; set; }
        [JsonProperty("style_color")]
        public string StyleColor { get; set; }
        [JsonProperty("style_description")]
        public string StyleDescription { get; set; }
        [JsonProperty("map_description")]
        public string MapDescription { get; set; }
    }
    //风格迁移：返回数据类型接收
    public class StyleGalleryResponse
    {
        [JsonProperty("success")]
        public bool Success { get; set; }
        [JsonProperty("page")]
        public int Page { get; set; }
        [JsonProperty("page_size")]
        public int PageSize { get; set; }
        [JsonProperty("total_count")]
        public int TotalCount { get; set; }
        [JsonProperty("total_pages")]
        public int TotalPages { get; set; }
        [JsonProperty("items")]
        public List<StyleImageInfo> Items { get; set; }
    }

    // 风格迁移请求数据模型
    public class StyleTransferRequest
    {
        [JsonProperty("session_id")]
        public string SessionId { get; set; }
      
        [JsonProperty("llm_model")]
        public string LlmModel { get; set; }

        [JsonProperty("llm_url")]
        public string LlmUrl { get; set; }

        [JsonProperty("api_key")]
        public string ApiKey { get; set; }

        [JsonProperty("image_id")]
        public string ImageId { get; set; }

        [JsonProperty("carto_style_json_str")]
        public string CartoStyleJsonStr { get; set; }

        [JsonProperty("layer_semantic_json_str")]
        public string LayerSemanticJsonStr { get; set; }

    }
    // 风格迁移继续请求数据模型
    public class StyleTransferContiRequest
    {
        [JsonProperty("session_id")]
        public string SessionId { get; set; }

        [JsonProperty("llm_model")]
        public string LlmModel { get; set; }

        [JsonProperty("llm_url")]
        public string LlmUrl { get; set; }

        [JsonProperty("api_key")]
        public string ApiKey { get; set; }

        [JsonProperty("image_id")]
        public string ImageId { get; set; }
    }

    // 本地图片风格迁移接口
    // 首次本地图片风格迁移
    public class UploadStyleImageInitRequest
    {
        public string SessionId { get; set; }          // session_id *
        public string LlmModel { get; set; }           // llm_model
        public string LlmUrl { get; set; }             // llm_url
        public string ApiKey { get; set; }             // api_key
        public string StyleImage { get; set; }         // style_image * (这里也是 string)
        public string CartoStyleJsonStr { get; set; }  // carto_style_json_str *
        public string LayerSemanticJsonStr { get; set; } // layer_semantic_json_str *
    }

    // 继续本地图片风格迁移
    public class UploadStyleImageContinueRequest
    {
        public string SessionId { get; set; }
        public string LlmModel { get; set; }           // llm_model
        public string LlmUrl { get; set; }             // llm_url
        public string ApiKey { get; set; }             // api_key
        public string StyleImage { get; set; }         // style_image * (这里也是 string)
    }

    public class MapDesignerClient
    {
        private readonly HttpClient _httpClient;
        //        
        private readonly string _baseUrl = "http://127.0.0.1:8000/api/chat";
        private readonly string _deleteUrl = "http://127.0.0.1:8000/api";
        // 新增：风格图库接口的基础路径
        private readonly string _galleryUrl = "http://127.0.0.1:8000/api/get_style_gallery";
        // 风格迁移的基础路径
        private readonly string _styleTransfer = "http://127.0.0.1:8000/api/style_transfer";
        // 本地图片上传的接口
        private readonly string _uploadUrl = "http://127.0.0.1:8000/api/upload_style_image";


        public MapDesignerClient()
        {
            _httpClient = new HttpClient();
            _httpClient.Timeout = TimeSpan.FromMinutes(60);
        }

        /// <summary>
        /// 开启新对话
        /// POST /api/v1/chat/start
        /// </summary>
        public async Task<AiAgentResponse> StartChatAsync(ChatStartRequest request, string _portUrl)
        {
            try
            {
                var url = $"{_portUrl}/api/chat/start";

                var json = JsonConvert.SerializeObject(request);
                var content = new StringContent(json, Encoding.UTF8, "application/json");

                var response = await _httpClient.PostAsync(url, content);
                var result = await response.Content.ReadAsStringAsync();

                //FileLogger.Info("[C#] StartChat Response: " + result);
                // ✅ 关键修改：直接反序列化成对象
                var obj = JsonConvert.DeserializeObject<AiAgentResponse>(result);

                return obj;
            }
            catch (Exception ex)
            {
                FileLogger.Info(
                    $"HTTP异常: {ex}"
                );

                throw;
            }
        }

        /// <summary>
        /// 继续多轮对话
        /// POST /api/v1/chat/continue
        /// </summary>
        public async Task<AiAgentResponse> ContinueChatAsync(ChatContinueRequest request, string _portUrl)
        {
            try
            {
                var url = $"{_portUrl}/api/chat/continue";

                var json = JsonConvert.SerializeObject(request);
                var content = new StringContent(json, Encoding.UTF8, "application/json");

                var response =await _httpClient.PostAsync(url, content);
                var result = await response.Content.ReadAsStringAsync();

                //FileLogger.Info("[C#] ContinueChat Response: " + result);
                // ✅ 关键修改：直接反序列化成对象
                var obj = JsonConvert.DeserializeObject<AiAgentResponse>(result);
                return obj;
            }
            catch (Exception ex)
            {
                Console.WriteLine(
                    $"[C# Client] 继续对话发生异常: {ex.Message}"
                );
                throw;
            }
        }

        /// <summary>
        /// 清空指定对话
        /// DELETE /api/v1/chat/clear
        /// </summary>
        public AiAgentResponse ClearChatAsync(string sessionId, string _portUrl)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(sessionId))
                {
                    return new AiAgentResponse
                    {
                        Success = false,
                        Message = "session_id 为空",
                        ErrorCode = 400
                    };
                }

                Console.WriteLine($"[C# Client] 正在清理会话: {sessionId}");

                var url = $"{_portUrl}/api/clear_session?session_id={sessionId}";

                var response = _httpClient.DeleteAsync(url).GetAwaiter().GetResult(); ;

                var result = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                Console.WriteLine($"[C# Client] 清理响应: {result}");

                var obj = JsonConvert.DeserializeObject<AiAgentResponse>(result);

                return obj;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[C# Client] 清理异常: {ex.Message}");

                return new AiAgentResponse
                {
                    Success = false,
                    Message = ex.Message,
                    ErrorCode = 500
                };
            }
        }

        /// <summary>
        /// 获取风格图库列表
        /// </summary>
        public async Task<StyleGalleryResponse> GetStyleGalleryAsync(
            string _portUrl,
            int page = 1,
            int pageSize = 10,
            string category = null,
            string keyword = null
            )
        {
            try
            {
                // 1. 构建 URL
                // 使用 UriBuilder 和 QueryHelpers 来正确处理 URL 编码
                // 使用 StringBuilder 或字符串插值配合 WebUtility.UrlEncode 来拼接
                string url = $"{_portUrl}/api/get_style_gallery?page={page}&page_size={pageSize}";

                if (!string.IsNullOrEmpty(category))
                {
                    // 这个UrlEncode主要是为了防止url因为包含中文路径导致fastapi报错
                    url += $"&category={System.Net.WebUtility.UrlEncode(category)}";
                }

                if (!string.IsNullOrEmpty(keyword))
                {
                    url += $"&keyword={System.Net.WebUtility.UrlEncode(keyword)}";
                }

                // 2. 发送 GET 请求
                var response = await _httpClient.GetAsync(url);
                var result = await response.Content.ReadAsStringAsync();

                FileLogger.Info($"[C#] GetStyleGallery Response: {result}");

                // 3. 反序列化 (使用 Newtonsoft.Json)
                var obj = JsonConvert.DeserializeObject<StyleGalleryResponse>(result);
                return obj;
            }
            catch (Exception ex)
            {
                FileLogger.Info($"[C#] 获取风格图库异常: {ex}");
                return null;
            }
        }

        /// <summary>
        /// 复用内部 HttpClient 下载图片字节流
        /// </summary>
        public async Task<byte[]> DownloadImageBytesAsync(string imageUrl)
        {
            try
            {
                return await _httpClient.GetByteArrayAsync(imageUrl);
            }
            catch (Exception ex)
            {
                FileLogger.Error($"[MapDesignerClient] 下载图片失败: {imageUrl}, 错误: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// 定义风格迁移功能的接口
        /// </summary>
        public async Task<AiAgentResponse> StyleTransferStart(StyleTransferRequest request, string _portUrl)
        {
            try
            {
                var url = $"{_portUrl}/api/style_transfer/start";

                var json = JsonConvert.SerializeObject(request);
                var content = new StringContent(json, Encoding.UTF8, "application/json");

                var response = await _httpClient.PostAsync(url, content);
                var result = await response.Content.ReadAsStringAsync();

                //FileLogger.Info("[C#] StyleTransfer Response: " + result);
                // ✅ 关键修改：直接反序列化成对象
                var obj = JsonConvert.DeserializeObject<AiAgentResponse>(result);

                return obj;
            }
            catch (Exception ex)
            {
                FileLogger.Info(
                    $"HTTP异常: {ex}"
                );
                throw;
            }
        }
        // ==========================================
        // ★ 同步版本：StyleTransferStart (不改 UI 线程)
        // ==========================================
        //public AiAgentResponse StyleTransferStartSync(StyleTransferRequest request)
        //{
        //    try
        //    {
        //        var url = $"{_styleTransfer}/start";

        //        var json = JsonConvert.SerializeObject(request);
        //        var content = new StringContent(json, Encoding.UTF8, "application/json");

        //        // 用 .GetAwaiter().GetResult() 代替 await
        //        var response = _httpClient.PostAsync(url, content).GetAwaiter().GetResult();
        //        var result = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();

        //        FileLogger.Info("[C#] StyleTransfer Response: " + result);
        //        var obj = JsonConvert.DeserializeObject<AiAgentResponse>(result);
        //        return obj;
        //    }
        //    catch (Exception ex)
        //    {
        //        FileLogger.Info($"HTTP异常: {ex}");
        //        throw;
        //    }
        //}

        public async Task<AiAgentResponse> StyleTransferContinue(StyleTransferContiRequest request, string _portUrl)
        {
            try
            {
                var url = $"{_portUrl}/api/style_transfer/continue";

                var json = JsonConvert.SerializeObject(request);
                var content = new StringContent(json, Encoding.UTF8, "application/json");

                var response = await _httpClient.PostAsync(url, content);
                var result = await response.Content.ReadAsStringAsync();

                //FileLogger.Info("[C#] StyleTransfer Response: " + result);
                // ✅ 关键修改：直接反序列化成对象
                var obj = JsonConvert.DeserializeObject<AiAgentResponse>(result);

                return obj;
            }
            catch (Exception ex)
            {
                FileLogger.Info(
                    $"HTTP异常: {ex}"
                );
                throw;
            }
        }
        //public AiAgentResponse StyleTransferContinueSync(StyleTransferContiRequest request)
        //{
        //    try
        //    {
        //        var url = $"{_styleTransfer}/continue";

        //        var json = JsonConvert.SerializeObject(request);
        //        var content = new StringContent(json, Encoding.UTF8, "application/json");

        //        var response = _httpClient.PostAsync(url, content).GetAwaiter().GetResult();
        //        var result = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();

        //        FileLogger.Info("[C#] StyleTransfer Response: " + result);
        //        var obj = JsonConvert.DeserializeObject<AiAgentResponse>(result);
        //        return obj;
        //    }
        //    catch (Exception ex)
        //    {
        //        FileLogger.Info($"HTTP异常: {ex}");
        //        throw;
        //    }
        //}

        /// <summary>
        /// 首次风格迁移（上传本地图片）
        /// </summary>
        public async Task<AiAgentResponse> UploadStyleImageStart(UploadStyleImageInitRequest req, string _portUrl)
        {
            var formData = new MultipartFormDataContent();
            formData.Add(new StringContent(req.SessionId ?? ""), "session_id");
            formData.Add(new StringContent(req.LlmModel ?? ""), "llm_model");
            formData.Add(new StringContent(req.LlmUrl ?? ""), "llm_url");
            formData.Add(new StringContent(req.ApiKey ?? ""), "api_key");
            // ⭐ 把 base64 转换回字节，以文件形式发送
            byte[] imageBytes = Convert.FromBase64String(req.StyleImage ?? "");
            formData.Add(new ByteArrayContent(imageBytes), "style_image", "upload.png");
            // 三个 string 字段都用默认值兜底
            formData.Add(new StringContent(req.CartoStyleJsonStr ?? "{}"), "carto_style_json_str");
            formData.Add(new StringContent(req.LayerSemanticJsonStr ?? "{}"), "layer_semantic_json_str");

            var response = await _httpClient.PostAsync($"{_portUrl}/api/upload_style_image/start", formData);
            var result = await response.Content.ReadAsStringAsync();

            // ⭐ 关键日志：看原始状态码和响应体
            FileLogger.Info($"[HTTP] {(int)response.StatusCode} {response.StatusCode} ← {_uploadUrl}/start");
            FileLogger.Info($"[HTTP Body] {result}");

            return JsonConvert.DeserializeObject<AiAgentResponse>(result);
        }

        /// <summary>
        /// 继续风格迁移（上传新图片）
        /// </summary>
        public async Task<AiAgentResponse> UploadStyleImageContinue(UploadStyleImageContinueRequest req, string _portUrl)
        {
            var url = $"{_portUrl}/api/upload_style_image/continue";

            var formData = new MultipartFormDataContent();
            formData.Add(new StringContent(req.SessionId ?? ""), "session_id");
            formData.Add(new StringContent(req.LlmModel ?? ""), "llm_model");
            formData.Add(new StringContent(req.LlmUrl ?? ""), "llm_url");
            formData.Add(new StringContent(req.ApiKey ?? ""), "api_key");
            // ⭐ 把 base64 转换回字节，以文件形式发送
            byte[] imageBytes = Convert.FromBase64String(req.StyleImage ?? "");
            formData.Add(new ByteArrayContent(imageBytes), "style_image", "upload.png");

            var response = await _httpClient.PostAsync(url, formData);
            var result = await response.Content.ReadAsStringAsync();

            // ⭐ 关键日志：看原始状态码和响应体
            FileLogger.Info($"[HTTP] {(int)response.StatusCode} {response.StatusCode} ← {_uploadUrl}/start");
            FileLogger.Info($"[HTTP Body] {result}");

            return JsonConvert.DeserializeObject<AiAgentResponse>(result);
        }
    }
}
