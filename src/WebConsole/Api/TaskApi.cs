// 作用：提供主线程异步任务的状态查询接口；不负责路由注册与任务执行。
using System.Net;
using DT_Tools.Commands;

namespace DT_Tools.WebConsole.Api
{
    public static class TaskApi
    {
        public static void Handle(HttpListenerContext ctx)
        {
            string raw = ctx.Request.QueryString["id"];
            if (!long.TryParse(raw, out long id) || id <= 0)
            {
                HttpServer.WriteJson(ctx.Response, CommandResult.Fail("invalid task id"));
                return;
            }

            if (!MainTaskQueue.TryGet(id, out bool done, out CommandResult result))
            {
                HttpServer.WriteJson(ctx.Response, CommandResult.Fail("unknown task id"));
                return;
            }

            HttpServer.WriteJson(ctx.Response, new
            {
                ok = true,
                done,
                result = done ? result : null,
            });
        }
    }
}
