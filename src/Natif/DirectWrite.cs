using System;
using System.Runtime.InteropServices;

namespace Design.Natif
{
    // DirectWrite, rendu par sa voie GDI pour ne charger aucun pilote graphique. Les interfaces COM sont
    // déclarées dans l'ordre de leur vtable ; les emplacements « _n » ne servent pas.

    [StructLayout(LayoutKind.Sequential)] public struct RectF { public float G, H, D, B; public RectF(float g, float h, float d, float b) { G = g; H = h; D = d; B = b; } }
    [StructLayout(LayoutKind.Sequential)] public struct MatriceDW { public float M11, M12, M21, M22, Dx, Dy; }
    [StructLayout(LayoutKind.Sequential)]
    public struct MesuresTexte
    {
        public float Gauche, Haut, Largeur, LargeurAvecEspaces, Hauteur, LargeurCadre, HauteurCadre;
        public uint ProfondeurBidi, Lignes;
    }
    [StructLayout(LayoutKind.Sequential)] public struct PlageTexte { public uint Debut, Longueur; }
    [StructLayout(LayoutKind.Sequential)] public struct FonctionPolice { public uint Etiquette, Parametre; }

    [ComImport, Guid("b859ee5a-d838-4b5b-a2e8-1adc7d93db48"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IDWriteFactory
    {
        void GetSystemFontCollection(out IDWriteFontCollection collection, [MarshalAs(UnmanagedType.Bool)] bool verifier);
        void _CreateCustomFontCollection(); void _RegisterFontCollectionLoader();
        void _UnregisterFontCollectionLoader(); void _CreateFontFileReference(); void _CreateCustomFontFileReference();
        void _CreateFontFace(); void _CreateRenderingParams(); void _CreateMonitorRenderingParams();
        void CreateCustomRenderingParams(float gamma, float contraste, float niveauClearType, int geometrie, int mode, out IntPtr parametres);
        void _RegisterFontFileLoader(); void _UnregisterFontFileLoader();
        void CreateTextFormat([MarshalAs(UnmanagedType.LPWStr)] string famille, IntPtr collection, int graisse, int style,
            int etirement, float taille, [MarshalAs(UnmanagedType.LPWStr)] string langue, out IDWriteTextFormat format);
        void CreateTypography(out IDWriteTypography typographie);
        void GetGdiInterop(out IDWriteGdiInterop gdi);
        void CreateTextLayout([MarshalAs(UnmanagedType.LPWStr)] string texte, int longueur, IDWriteTextFormat format,
            float largeurMax, float hauteurMax, out IDWriteTextLayout mise);
    }

    [ComImport, Guid("a84cee02-3eea-4eee-a827-87c1a02a0fcc"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IDWriteFontCollection
    {
        [PreserveSig] uint GetFontFamilyCount();
        void GetFontFamily(uint index, out IDWriteFontFamily famille);
        void FindFamilyName([MarshalAs(UnmanagedType.LPWStr)] string nom, out uint index, [MarshalAs(UnmanagedType.Bool)] out bool existe);
    }

    [ComImport, Guid("da20d8ef-812a-4c43-9802-62ec4abd7add"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IDWriteFontFamily
    {
        // IDWriteFontList (3 méthodes)
        void _GetFontCollection(); [PreserveSig] uint _GetFontCount(); void _GetFont();
        // IDWriteFontFamily
        void _GetFamilyNames();
        void GetFirstMatchingFont(int graisse, int etirement, int style, out IDWriteFont police);
    }

    [ComImport, Guid("acd16696-8c14-4f5d-877e-fe3fc1d32737"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IDWriteFont
    {
        void _GetFontFamily(); [PreserveSig] int _GetWeight(); [PreserveSig] int _GetStretch(); [PreserveSig] int _GetStyle();
        [PreserveSig] int _IsSymbolFont(); void _GetFaceNames(); void _GetInformationalStrings(); [PreserveSig] int _GetSimulations();
        void _GetMetrics();
        void HasCharacter(uint code, [MarshalAs(UnmanagedType.Bool)] out bool present);
    }

    [ComImport, Guid("1edd9491-9853-4299-898f-6432983b6f3a"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IDWriteGdiInterop
    {
        void _CreateFontFromLOGFONT(); void _ConvertFontToLOGFONT(); void _ConvertFontFaceToLOGFONT(); void _CreateFontFaceFromHdc();
        void CreateBitmapRenderTarget(IntPtr hdc, uint largeur, uint hauteur, out IDWriteBitmapRenderTarget cible);
    }

    [ComImport, Guid("5e5a32a3-8dff-4773-9ff6-0696eab77267"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IDWriteBitmapRenderTarget
    {
        void DrawGlyphRun(float x, float y, int mesure, IntPtr glyphes, IntPtr parametres, uint couleur, out Win32.RECT encre);
        [PreserveSig] IntPtr GetMemoryDC();
        [PreserveSig] float _GetPixelsPerDip();
        void SetPixelsPerDip(float p);
        void _GetCurrentTransform(); void _SetCurrentTransform(); void _GetSize();
        void Resize(uint largeur, uint hauteur);
    }

    [ComImport, Guid("9c906818-31d7-4fd3-a151-7c5e225db55a"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IDWriteTextFormat
    {
        void SetTextAlignment(int a); void SetParagraphAlignment(int a); void SetWordWrapping(int c);
    }

    [ComImport, Guid("55f1112b-1dc2-4b3c-9541-f46894ed85b6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IDWriteTypography { void AddFontFeature(FonctionPolice f); }

    // Rendu d'une mise en page : DirectWrite rappelle cet objet pour chaque suite de glyphes.
    [ComImport, Guid("ef8a8135-5cc6-45fe-8825-c5a0724eb819"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IDWriteTextRenderer
    {
        [PreserveSig] int IsPixelSnappingDisabled(IntPtr contexte, out int desactive);
        [PreserveSig] int GetCurrentTransform(IntPtr contexte, out MatriceDW m);
        [PreserveSig] int GetPixelsPerDip(IntPtr contexte, out float p);
        [PreserveSig] int DrawGlyphRun(IntPtr contexte, float x, float y, int mesure, IntPtr glyphes, IntPtr description, IntPtr effet);
        [PreserveSig] int DrawUnderline(IntPtr contexte, float x, float y, IntPtr souligne, IntPtr effet);
        [PreserveSig] int DrawStrikethrough(IntPtr contexte, float x, float y, IntPtr barre, IntPtr effet);
        [PreserveSig] int DrawInlineObject(IntPtr contexte, float x, float y, IntPtr objet, int lateral, int droiteAGauche, IntPtr effet);
    }

    [ComImport, Guid("53737037-6d14-410b-9bfe-0b182bb70961"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IDWriteTextLayout
    {
        // IDWriteTextFormat (25 méthodes)
        void SetTextAlignment(int a); void SetParagraphAlignment(int a); void SetWordWrapping(int c);
        void _SetReadingDirection(); void _SetFlowDirection(); void _SetIncrementalTabStop(); void _SetTrimming();
        void _SetLineSpacing(); [PreserveSig] int _GetTextAlignment(); [PreserveSig] int _GetParagraphAlignment();
        [PreserveSig] int _GetWordWrapping(); [PreserveSig] int _GetReadingDirection(); [PreserveSig] int _GetFlowDirection();
        [PreserveSig] float _GetIncrementalTabStop(); void _GetTrimming(); void _GetLineSpacing(); void _GetFontCollection();
        [PreserveSig] uint _GetFontFamilyNameLength(); void _GetFontFamilyName(); [PreserveSig] int _GetFontWeight();
        [PreserveSig] int _GetFontStyle(); [PreserveSig] int _GetFontStretch(); [PreserveSig] float _GetFontSize();
        [PreserveSig] uint _GetLocaleNameLength(); void _GetLocaleName();
        // IDWriteTextLayout
        void SetMaxWidth(float l); void SetMaxHeight(float h); void _SetFontCollection(); void _SetFontFamilyName();
        void SetFontWeight(int graisse, PlageTexte plage); void _SetFontStyle(); void _SetFontStretch();
        void _SetFontSize(); void _SetUnderline(); void _SetStrikethrough(); void _SetDrawingEffect(); void _SetInlineObject();
        void SetTypography(IDWriteTypography t, PlageTexte plage); void _SetLocaleName();
        [PreserveSig] float _GetMaxWidth(); [PreserveSig] float _GetMaxHeight(); void _GetFontCollection2();
        void _GetFontFamilyNameLength2(); void _GetFontFamilyName2(); void _GetFontWeight2(); void _GetFontStyle2();
        void _GetFontStretch2(); void _GetFontSize2(); void _GetUnderline(); void _GetStrikethrough(); void _GetDrawingEffect();
        void _GetInlineObject(); void _GetTypography(); void _GetLocaleNameLength2(); void _GetLocaleName2();
        void Draw(IntPtr contexte, IDWriteTextRenderer recepteur, float x, float y);
        void _GetLineMetrics();
        void GetMetrics(out MesuresTexte m);
    }

    public static class DirectWrite
    {
        public const int GRAISSE_LEGERE = 300, GRAISSE_NORMALE = 400, GRAISSE_MOYENNE = 500, GRAISSE_DEMI_GRAS = 600, GRAISSE_GRASSE = 700;
        public const int ALIGNE_DEBUT = 0, ALIGNE_FIN = 1, ALIGNE_CENTRE = 2, SANS_RETOUR = 1;
        public const int RENDU_NATUREL_SYMETRIQUE = 5, GEOMETRIE_RVB = 1;

        [DllImport("dwrite.dll")]
        static extern int DWriteCreateFactory(int type, ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object fabrique);

        public static IDWriteFactory CreerFabrique()
        {
            Guid iid = typeof(IDWriteFactory).GUID; object f;
            Marshal.ThrowExceptionForHR(DWriteCreateFactory(0, ref iid, out f));
            return (IDWriteFactory)f;
        }

        // Première famille installée de la liste, sinon la dernière. Segoe UI Variable et Segoe Fluent Icons
        // n'existent que depuis Windows 11.
        public static string Choisir(Func<string, bool> presente, params string[] familles)
        {
            foreach (var f in familles) if (presente(f)) return f;
            return familles[familles.Length - 1];
        }

        // Cherche la famille dans la collection de DirectWrite, puisque c'est lui qui dessine.
        public static bool FamillePresente(string nom)
        {
            try
            {
                IDWriteFontCollection c; CreerFabrique().GetSystemFontCollection(out c, false);
                uint i; bool existe; c.FindFamilyName(nom, out i, out existe);
                Marshal.ReleaseComObject(c);
                return existe;
            }
            catch (Exception) { return false; }
        }

        // Vrai si la famille elle-même contient le caractère. Faux si elle est absente.
        public static bool CaracterePresent(string famille, int code)
        {
            IDWriteFontCollection c = null; IDWriteFontFamily f = null; IDWriteFont p = null;
            try
            {
                CreerFabrique().GetSystemFontCollection(out c, false);
                uint i; bool existe; c.FindFamilyName(famille, out i, out existe);
                if (!existe) return false;
                c.GetFontFamily(i, out f);
                f.GetFirstMatchingFont(GRAISSE_NORMALE, 5, 0, out p);
                bool present; p.HasCharacter((uint)code, out present);
                return present;
            }
            catch (Exception) { return false; }
            finally { foreach (object o in new object[] { p, f, c }) if (o != null) Marshal.ReleaseComObject(o); }
        }

        // Retire du texte les icônes (U+E000 à U+F8FF) absentes de la police, qui change avec la version de
        // Windows. Mieux vaut un libellé seul qu'un carré vide.
        public static string SansIconesAbsentes(string texte, Func<int, bool> presente)
        {
            System.Text.StringBuilder s = null;
            for (int i = 0; i < texte.Length; i++)
            {
                char ch = texte[i];
                bool retiree = ch >= '\uE000' && ch <= '\uF8FF' && !presente(ch);
                if (retiree && s == null) s = new System.Text.StringBuilder(texte, 0, i, texte.Length);
                else if (!retiree && s != null) s.Append(ch);
            }
            return s == null ? texte : s.ToString();
        }

        public static uint Etiquette(string quatre)
        {
            return (uint)(quatre[0] | (quatre[1] << 8) | (quatre[2] << 16) | (quatre[3] << 24));
        }
    }
}
