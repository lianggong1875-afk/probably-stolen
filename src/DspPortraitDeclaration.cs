namespace DeepSpacePawn
{
    /// <summary>
    /// Portrait Studio 角色与表情差分来源声明（仅供其 Mono.Cecil IL 扫描识别，永不调用）。
    ///
    /// 原理：Portrait Studio 遍历模组 DLL 的方法 IL，识别紧邻 `ldstr` 之后的
    /// `stfld StoreClient::spriteName`，据此将全部自定义立绘与差分归属到本模组。
    ///
    /// 严禁改写成循环、查表或方法调用，否则 IL 丢失 `ldstr + stfld` 形态、扫描立刻失效。
    /// 本类零运行时开销、零权限、不注册 static-v1/dynamic 写图协议，绝不干扰自带表情差分显示。
    /// </summary>
    internal static class DspPortraitDeclaration
    {
        internal static void DeclareForStudio(StoreClient client)
        {
            // 芙蕾雅·柯涅尔
            client.spriteName = "freya_cornell_portrait";

            // 伞萝萝（常态 + 三表情差分）
            client.spriteName = "shuangluoluo_portrait";
            client.spriteName = "shuangluoluo_happy";
            client.spriteName = "shuangluoluo_sad";
            client.spriteName = "shuangluoluo_afraid";

            // 塞壬（常态 + 三表情差分）
            client.spriteName = "siren_portrait";
            client.spriteName = "siren_happy";
            client.spriteName = "siren_sad";
            client.spriteName = "siren_afraid";

            // 斯塔（常态 + 三表情差分）
            client.spriteName = "star_portrait";
            client.spriteName = "star_happy";
            client.spriteName = "star_sad";
            client.spriteName = "star_afraid";
        }
    }
}
