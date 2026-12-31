using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyDude.EditorTools
{
    /// <summary>A small moving picture of what a part does. It shows the idea, not the animation or the values of anybody.</summary>
    public sealed class PartPicture
    {
        /// <param name="type">The class that is the part.</param>
        /// <param name="field">The value of it that is the part; empty when it is the class itself.</param>
        /// <param name="still">The moment from 0 to 1 that says most, for where it stands still.</param>
        /// <param name="draw">Draws it at a moment from 0 to 1, over and over.</param>
        /// <param name="seconds">How long it takes.</param>
        public PartPicture(Type type, string field, float still, Action<PartStage, float> draw, float seconds = 2.2f) => (Type, Field, Still, Draw, Seconds) = (type, field, still, draw, seconds);

        internal Type Type { get; }
        internal string Field { get; }
        internal float Still { get; }
        internal float Seconds { get; }
        internal Action<PartStage, float> Draw { get; }
    }

    /// <summary>
    /// Gives parts their pictures: menus and the Parts window show them. Derive from it in an editor assembly and give it a
    /// constructor without parameters; it is found by itself.
    /// </summary>
    [NoAutoStaticsCleanup]
    public abstract class PartPictures
    {
        /// <summary>The pictures.</summary>
        protected internal abstract IEnumerable<PartPicture> All { get; }

        static List<PartPicture> known;
        static List<PartPicture> Known => known ??= TypeCache.GetTypesDerivedFrom<PartPictures>().Where(t => !t.IsAbstract && t.GetConstructor(Type.EmptyTypes) != null).SelectMany(t => ((PartPictures)Activator.CreateInstance(t)).All).ToList();

        /// <summary>The picture of a class, or of a value of it; null for one without.</summary>
        internal static PartPicture Of(Type type, string field = "") => type == null ? null : Known.Find(p => p.Type == type && p.Field == field);

        /// <summary>The picture of a part; null for one without.</summary>
        internal static PartPicture Of(PartLabel label) => label.matches.Select(m => Of(m.Type, m.field)).FirstOrDefault(p => p != null);
    }

    /// <summary>Shows a <see cref="PartPicture"/>.</summary>
    sealed class PartPictureView : VisualElement
    {
        readonly bool moves;
        PartPicture picture;
        double began;

        /// <param name="moves">False: it stands still.</param>
        public PartPictureView(PartPicture picture, bool moves)
        {
            this.moves = moves;
            AddToClassList("part-picture");
            EnableInClassList("part-picture--small", !moves);
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Paint;
            Show(picture);
            // Only while it is on the screen.
            if (moves) schedule.Execute(MarkDirtyRepaint).Every(33);
        }

        /// <summary>Shows another one from its beginning.</summary>
        public void Show(PartPicture now)
        {
            if (now == picture && now != null) return;
            (picture, began) = (now, EditorApplication.timeSinceStartup);
            EnableInClassList("part-picture--none", now == null);
            MarkDirtyRepaint();
        }

        void Paint(MeshGenerationContext context)
        {
            if (picture == null || contentRect.width < 1f || contentRect.height < 1f) return;
            float time = moves ? Mathf.Repeat((float)(EditorApplication.timeSinceStartup - began) / picture.Seconds, 1f) : picture.Still;
            picture.Draw(new PartStage(context.painter2D, contentRect), time);
        }
    }
}
