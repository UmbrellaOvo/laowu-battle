using UnityEngine;

namespace LaoWu.Game
{
    /// <summary>Runtime OS font with CJK glyphs (Windows: YaHei/SimHei, Android: Noto Sans CJK).</summary>
    public static class UiFont
    {
        private static Font _font;

        public static Font Get()
        {
            if (_font != null) return _font;

            string[] candidates =
            {
                "Microsoft YaHei UI",
                "Microsoft YaHei",
                "SimHei",
                "Noto Sans CJK SC",
                "Noto Sans SC",
                "Droid Sans Fallback",
                "Arial Unicode MS",
                "Arial"
            };
            _font = Font.CreateDynamicFontFromOSFont(candidates, 24);
            if (_font == null)
            {
                _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            return _font;
        }
    }
}
