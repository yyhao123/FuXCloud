using System.Net;
using CloudApi.Models;
using CloudApi.Services;

namespace CloudApi.Endpoints;

// Spark 公开接口：全部在 /spark-control-boot/ 下面，全部返回 HTTP 200 + 外壳。
// 这里的每一个 handler 都不能抛未捕获异常、不能返回 ProblemDetails，
// 否则客户端读到的不是外壳。业务失败一律用 SparkEnvelope.Fail。
public static class SparkEndpoints
{
    public static void MapSparkEndpoints(this WebApplication app)
    {
        var api2 = app.MapGroup("/spark-control-boot/sparkNew/api2");
        var spark = app.MapGroup("/spark-control-boot/spark/api");

        // 4.1.1 发送验证码：历史拼写 queryVerfyCode 必须保留，
        // 顺带兼容正确拼写 queryVerifyCode，旧客户端和新客户端都能用。
        api2.MapGet("/queryVerfyCode", HandleQueryVerfyCode);
        api2.MapGet("/queryVerifyCode", HandleQueryVerfyCode);

        // 4.1.2 注册：历史拼写 regiest 必须保留，顺带兼容 register。
        api2.MapPost("/regiest", HandleRegiest);
        api2.MapPost("/register", HandleRegiest);

        // 4.1.3 登录：token 放在 message 里，result 必须是 null。
        api2.MapPost("/authLogin", HandleAuthLogin);

        // 4.2.1 上传备份：token 在 query 里，文件在表单 file 字段里。
        api2.MapPost("/agentFileUpload", HandleAgentFileUpload);

        // 4.2.2 最新备份地址：返回的 message 是绝对 HTTPS 下载地址。
        api2.MapGet("/agentFileDownload", HandleAgentFileDownload);

        // 备份文件直连下载：这一步返回的是二进制文件本身，不是外壳，
        // 所以这里用正常的 HTTP 状态（401/404/500），客户端是在拿到
        // 上一步的外壳地址后才来 GET 这个地址的。
        api2.MapGet("/agentFileDownload/file", HandleAgentFileDownloadFile);

        // 4.3.1 灯库查询：token 在 Customer-Token 头里（也兼容 query/Bearer）。
        api2.MapGet("/queryLatestFixtureLibrary", HandleQueryLatestFixtureLibrary);

        // 灯库文件直连下载：按记录 id 取，避免查询后版本变了导致 SHA 对不上。
        api2.MapGet("/fixtureDownload/{id:long}", HandleFixtureDownload);

        // 4.4.1 版本检查：免登录，type=2 是 EffectConsole，type=0 是 Unity 渲染器。
        spark.MapGet("/versionCheck", HandleVersionCheck);

        // 4.5.1 技术支持列表：免登录，没数据时返回成功空数组，不是 404。
        spark.MapGet("/technicalSupportList", HandleTechnicalSupportList);
    }

    private static IResult Ok(string message, object? result = null) =>
        SparkEnvelope.ToResult(SparkEnvelope.Ok(message, result));

    private static IResult Fail(int code, string message) =>
        SparkEnvelope.ToResult(SparkEnvelope.Fail(code, message));

    private static async Task<T?> ReadJsonAsync<T>(HttpRequest request)
        where T : class
    {
        try
        {
            return await request.ReadFromJsonAsync<T>();
        }
        catch
        {
            return null;
        }
    }

    private static async Task<IResult> HandleQueryVerfyCode(
        HttpRequest request,
        IVerificationCodeService codes)
    {
        // 历史参数名 reciverUser（缺 e）优先，正确拼写 receiverUser 也兼容。
        var email = request.Query["reciverUser"].ToString();
        if (string.IsNullOrWhiteSpace(email))
        {
            email = request.Query["receiverUser"].ToString();
        }

        if (string.IsNullOrWhiteSpace(email))
        {
            return Fail(400, "邮箱不能为空。");
        }

        try
        {
            await codes.SendAsync(email);
            return Ok("验证码发送成功");
        }
        catch (VerificationCodeException ex)
        {
            // 邮件服务没配是服务端配置问题，用 500；格式、频率这些是请求问题，用 400。
            return Fail(ex.Message.Contains("未配置") ? 500 : 400, ex.Message);
        }
        catch
        {
            return Fail(500, "验证码发送失败，请稍后再试。");
        }
    }

    private static async Task<IResult> HandleRegiest(
        HttpRequest request,
        ICustomerService customers,
        IVerificationCodeService codes)
    {
        var body = await ReadJsonAsync<SparkRegisterRequest>(request);
        if (body is null)
        {
            return Fail(400, "请求格式不正确。");
        }

        var username = (body.Username ?? "").Trim();
        if (username.Length == 0)
        {
            return Fail(400, "用户名不能为空。");
        }

        // 先查重名：重名时不消耗验证码，用户换个邮箱直接再试就行。
        if (await customers.GetByUsernameAsync(username) is not null)
        {
            return Fail(409, "用户名已存在，请换一个邮箱再注册。");
        }

        try
        {
            await codes.VerifyAsync(username, body.VerifyCode);
        }
        catch (VerificationCodeException ex)
        {
            return Fail(400, ex.Message);
        }

        try
        {
            await customers.CreateAsync(new CreateCustomerRequest
            {
                Username = username,
                Password = body.Password,
                CompanyName = body.Company ?? "",
                Country = body.Country ?? "",
                JobTitle = body.Duties ?? "",
                Phone = body.Phone ?? "",
            }, source: "Client");
            return Ok("注册成功!");
        }
        catch (InvalidCustomerException ex)
        {
            return Fail(400, ex.Message);
        }
        catch (DuplicateCustomerException)
        {
            return Fail(409, "用户名已存在，请换一个邮箱再注册。");
        }
    }

    private static async Task<IResult> HandleAuthLogin(
        HttpRequest request,
        ICustomerService customers,
        ICustomerAuthService authService)
    {
        var body = await ReadJsonAsync<LoginRequest>(request);
        if (body is null)
        {
            return Fail(400, "请求格式不正确。");
        }

        if (!authService.IsConfigured)
        {
            return Fail(500, "客户认证未配置，请联系管理员。");
        }

        try
        {
            var record = await customers.ValidateLoginAsync(body.Username, body.Password);
            await customers.UpdateLastLoginAsync(record.Id);
            var token = authService.CreateToken(record, out _);

            // 规范要求：token 必须放在 message 里，result 必须是 null。
            return Ok(token);
        }
        catch (CustomerLoginFailedException ex)
        {
            var code = ex.Message.Contains("禁用") || ex.Message.Contains("过期") || ex.Message.Contains("尚未开始")
                ? 403
                : 401;
            return Fail(code, ex.Message);
        }
    }

    private static async Task<IResult> HandleAgentFileUpload(
        HttpRequest request,
        ISparkTokenService tokens,
        IBackupService backups,
        IConfiguration configuration)
    {
        var validation = await tokens.ValidateAsync(request);
        if (!validation.IsValid || validation.Customer is null)
        {
            return Fail(validation.ErrorCode, validation.ErrorMessage);
        }

        IFormCollection form;
        try
        {
            form = await request.ReadFormAsync();
        }
        catch
        {
            return Fail(400, "表单读取失败，文件可能超过大小上限或上传中断。");
        }

        var file = form.Files["file"] ?? (form.Files.Count > 0 ? form.Files[0] : null);
        if (file is null || file.Length == 0)
        {
            return Fail(400, "请先选择备份文件。");
        }

        try
        {
            await using var stream = file.OpenReadStream();
            await backups.UploadAsync(validation.Customer.Id, file.FileName, stream);
            var url = BackupDownloadUrl(configuration, validation.Token);
            return Ok(url);
        }
        catch (SparkFileException ex)
        {
            return Fail(400, ex.Message);
        }
        catch
        {
            return Fail(500, "备份上传失败，请稍后再试。");
        }
    }

    private static async Task<IResult> HandleAgentFileDownload(
        HttpRequest request,
        ISparkTokenService tokens,
        IBackupService backups,
        IConfiguration configuration)
    {
        var validation = await tokens.ValidateAsync(request);
        if (!validation.IsValid || validation.Customer is null)
        {
            return Fail(validation.ErrorCode, validation.ErrorMessage);
        }

        var latest = await backups.GetLatestAsync(validation.Customer.Id);
        if (latest is null)
        {
            return Fail(404, "暂无备份。");
        }

        return Ok(BackupDownloadUrl(configuration, validation.Token));
    }

    private static string BackupDownloadUrl(IConfiguration configuration, string token) =>
        $"{SparkHelpers.PublicBaseUrl(configuration)}/spark-control-boot/sparkNew/api2/agentFileDownload/file?token={WebUtility.UrlEncode(token)}";

    private static async Task<IResult> HandleAgentFileDownloadFile(
        HttpRequest request,
        ISparkTokenService tokens,
        IBackupService backups)
    {
        var validation = await tokens.ValidateAsync(request);
        if (!validation.IsValid || validation.Customer is null)
        {
            return Results.Unauthorized();
        }

        var latest = await backups.GetLatestAsync(validation.Customer.Id);
        if (latest is null)
        {
            return Results.NotFound();
        }

        var path = backups.GetFilePath(latest);
        if (!File.Exists(path))
        {
            return Results.Problem("备份文件不存在，请重新上传。", statusCode: 500);
        }

        var stream = File.OpenRead(path);
        return Results.File(stream, "application/octet-stream", latest.OriginalFileName, enableRangeProcessing: true);
    }

    private static async Task<IResult> HandleQueryLatestFixtureLibrary(
        HttpRequest request,
        ISparkTokenService tokens,
        IFixtureLibraryService fixtures,
        IConfiguration configuration)
    {
        var validation = await tokens.ValidateAsync(request);
        if (!validation.IsValid || validation.Customer is null)
        {
            return Fail(validation.ErrorCode, validation.ErrorMessage);
        }

        var libraryCode = request.Query["libraryCode"].ToString();
        if (string.IsNullOrWhiteSpace(libraryCode))
        {
            libraryCode = "default";
        }

        var record = await fixtures.GetLatestPublishedAsync(libraryCode.Trim());
        if (record is null)
        {
            return Fail(404, "暂无灯库版本。");
        }

        var zipPath = $"{SparkHelpers.PublicBaseUrl(configuration)}/spark-control-boot/sparkNew/api2/fixtureDownload/{record.Id}?token={WebUtility.UrlEncode(validation.Token)}";
        return Ok("操作成功！", new FixtureLibraryResult
        {
            Id = record.Id.ToString(),
            LibraryId = record.LibraryCode,
            VersionNo = record.VersionNo,
            Status = record.Status,
            ZipPath = zipPath,
            Sha256 = record.Sha256,
            ZipSize = record.ZipSize,
            ProductCount = record.ProductCount,
            ImageCount = record.ImageCount,
            WarningCount = record.WarningCount,
            Remark = record.Remark,
            FinishTime = record.FinishTime,
        });
    }

    private static async Task<IResult> HandleFixtureDownload(
        long id,
        HttpRequest request,
        ISparkTokenService tokens,
        IFixtureLibraryService fixtures)
    {
        var validation = await tokens.ValidateAsync(request);
        if (!validation.IsValid || validation.Customer is null)
        {
            return Results.Unauthorized();
        }

        var record = await fixtures.GetByIdAsync(id);
        if (record is null || !record.IsPublished || record.Status != "SUCCESS")
        {
            return Results.NotFound();
        }

        var path = fixtures.GetFilePath(record);
        if (!File.Exists(path))
        {
            return Results.Problem("灯库文件不存在，请联系管理员重新上传。", statusCode: 500);
        }

        var stream = File.OpenRead(path);
        return Results.File(stream, "application/octet-stream", record.OriginalFileName, enableRangeProcessing: true);
    }

    private static async Task<IResult> HandleVersionCheck(
        HttpRequest request,
        IReleaseService releases,
        IConfiguration configuration)
    {
        var typeText = request.Query["type"].ToString();
        if (!int.TryParse(typeText, out var typeValue))
        {
            return Fail(400, "type 参数不能为空，且必须是整数，例如：?type=2");
        }

        // type 到应用名的映射来自配置，默认 2=EffectConsole、0=UnityRenderer；
        // 以后加新类型时改配置就行，不用改代码。
        var apps = configuration.GetSection("Spark:VersionCheckApps").Get<Dictionary<string, string>>()
            ?? new Dictionary<string, string> { ["2"] = "EffectConsole", ["0"] = "UnityRenderer" };
        if (!apps.TryGetValue(typeText.Trim(), out var appName))
        {
            return Fail(404, "暂无该类型的版本。");
        }

        var latest = await releases.GetLatestAsync(appName, "windows-x64", "stable");
        if (latest is null)
        {
            return Fail(404, "暂无已发布的版本。");
        }

        if (string.IsNullOrWhiteSpace(latest.Md5))
        {
            return Fail(500, "版本文件校验信息缺失，请联系管理员重新上传。");
        }

        var createTime = latest.PublishedAt ?? latest.CreatedAt;
        return Ok("操作成功！", new VersionCheckResult
        {
            Id = latest.Id.ToString(),
            ApkPath = $"{SparkHelpers.PublicBaseUrl(configuration)}/api/releases/{latest.Id}/download",
            ApkMd5 = latest.Md5,
            ApkVersion = latest.Version,
            UpgradeFlag = latest.IsMandatory ? "1" : "0",
            ApkType = typeText.Trim(),
            CreateBy = "admin",
            CreateTime = SparkHelpers.ToBeijingString(createTime),
        });
    }

    private static async Task<IResult> HandleTechnicalSupportList(
        ISupportLinkService supports)
    {
        var list = await supports.ListPublishedAsync();

        // 公开列表严格按规范字段返回，不带 isPublished（那是管理用的字段）。
        var result = list.Select(item => new
        {
            id = item.Id,
            platformName = item.PlatformName,
            logUrl = item.LogUrl,
            platformUrl = item.PlatformUrl,
            sortIndex = item.SortIndex,
        }).ToList();
        return Ok("操作成功！", result);
    }
}
