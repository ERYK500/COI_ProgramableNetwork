using Mafi.Core.Syncers;
using Mafi.Unity.InputControl.Inspectors;
using Mafi.Unity;
using System.Collections.Generic;
using System.Linq;
using Mafi.Collections;
using Mafi.Core;
using Mafi.Core.Entities;
using Mafi;
using Mafi.Core.Entities.Dynamic;
using Mafi.Localization;
using System;
using ProgramableNetwork.Python;
using Mafi.Unity.Ui;
using Mafi.Unity.UiToolkit.Library;
using Mafi.Unity.UiToolkit.Component;
using Mafi.Unity.Ui.Library;
using Mafi.Core.Entities.Static;
using Mafi.Unity.UiToolkit.Library.FloatingPanel;
using Mafi.Core.SaveGame;
using Mafi.Core.Input;
using UnityEngine;
using System.Xml.Serialization;
using Mafi.Unity.Ports.Io;

namespace ProgramableNetwork.Ui
{
    public class Sizes
    {
        public static readonly Px BLOCK_SIZE = 32.px();
        public static readonly Px IMAGE_SIZE = 28.px();
        public static readonly Px IMAGE_PADDING = 2.px();
    }

    public partial class ControllerView : Column
    {
        public static Module m_lastCreated;
        private LocStr? m_decription;
        private Category m_category;
        private readonly ControllerInspector m_controller;
        private List<IDataUpdater> m_updaters;
        private bool m_pickNew;
        private readonly Action m_refresh;
        private Img img;
        private Px X;
        private Px Y;
        private Texture2D textr;

        public ControllerView(ControllerInspector controller, Action refresh)
            : base(gap: 5)
        {
            m_controller = controller;
            m_updaters = new List<IDataUpdater>();
            m_refresh = refresh;
            AddModuleImplementation(refresh);

            this.Observe(() => img)
                .Observe(() => controller.m_higlightedOutput ?? controller.m_higlightedInput)
                .Observe(() => controller.m_showsLinks)
                .Do((image, highlight, force) =>
                {
                    if (image == null) return;
                    image.VisibleForRender(highlight != null || force);
                });
        }

        public Controller Entity => m_controller.Entity;

        public Dictionary<long, (int x, int y)> ModulePlacementCache { get; } = new Dictionary<long, (int x, int y)>();
        public ControllerInspector Inspector => m_controller;

        public Module LastCreated => m_lastCreated;

        private void AddModuleImplementation(Action refresh)
        {
            this.Observe(() => Entity).Do((entity) => {
                m_decription = null;
                m_controller.OutputConnection = null;
                m_controller.EntityHighlighterSelectable.ClearAllHighlights();
                m_updaters.Clear();

                if (entity != null)
                {
                    RedrawComponents(Entity.Modules.Select(m => m.Id).ToLyst());
                }
            });
            this.Observe(WasOrderChanged, new ModuleIdComparator()).Do(RedrawComponents);
        }

        private IEnumerable<long> WasOrderChanged()
        {
            return Entity?.Rows?.SelectMany(item => item)?.Select(item => item.ModuleId);
        }

        public void RedrawComponents()
        {
            if (Entity != null)
            {
                RedrawComponents(new Lyst<long>());
            }
        }

        private void RedrawComponents(Lyst<long> modules)
        {
            Clear();
            ModulePlacementCache.Clear();

            for (int i = 0; i < Entity.Rows.Count; i++)
            {
                var rowElement = new Row();
                rowElement.Height(Sizes.BLOCK_SIZE * 4);
                rowElement.Width(Entity.Prototype.Columns * Sizes.BLOCK_SIZE);

                var row = Entity.Rows[i];
                for (int j = 0; j < row.Count; j++)
                {
                    if (!row[j].Placement) continue;

                    var module = (Entity.Modules ?? new Lyst<Module>())
                        .AsEnumerable()
                        .FirstOrDefault(m => m.Id == row[j].ModuleId);

                    if (module == null)
                    {
                        AddFreeSlot(rowElement, i, j);
                        continue;
                    }
                    rowElement.Add(new ModuleView(module, this, m_controller.Context, false, () => RedrawComponents(modules)));
                    ModulePlacementCache[module.Id] = (i, j);
                }

                Add(rowElement);
            }

            RepaintLines(Entity.Prototype, m_controller.m_higlightedOutput?.ModuleId, m_controller.m_showsLinks);
        }

        private void RepaintLines(ControllerProto proto, long? highlight, bool forceShow)
        {
            try
            {
                if (img != null && img.IsAttached)
                    img.RemoveFromHierarchy();

                X = (Sizes.BLOCK_SIZE * proto.Columns);
                Y = (4 * Sizes.BLOCK_SIZE * proto.Rows) + (3 * 5);
                // Sizes of the connection draw overlay texture
                // The connection draw overlay texture
                textr = new Texture2D(X.Pixels.FloorToInt(), Y.Pixels.FloorToInt());
                drawConnectionLines(X.Pixels.FloorToInt(), Y.Pixels.FloorToInt(), textr, highlight);

                img = new Img(textr);
                img.Size(X, Y);
                img.IgnoreInputPicking().AbsolutePositionCenter(null, new Px?(0)).BringToFront();
                img.VisibleForRender(false);
                Add(img);
            }
            catch (Exception e)
            {
                Log.Error("[RepaintLines]");
                Log.Exception(e);
            }
        }

        private void drawConnectionLines(int X, int Y, Texture2D textr, long? moduleId)
        {
            ColorRgba ConnectionColorRGBA = ColorRgba.CornflowerBlue.SetA(127);
            Color ConnectionColor = ConnectionColorRGBA.ToColor(); // line color
            // Set the texture to fully transparent (since by default it's filled with half transparent gray/grey pixels)
            Color[] buf = new Color[X * Y];
            //System.Array.Fill<Color>(buf, Color.clear);
            textr.SetPixelData(buf, 0, 0);
            // Function that draws the line
            //   from an output at srcPos module grid position
            //   to an input at dstPos module grid position
            void drawConnectionLine((int y1, int x1) srcPos, (int y2, int x2) dstPos)
            {
                const int Stroke = 3; // The number of pixels on each side of the center of a line
                const int DotSize = 10; // The pixel width of a connection dot
                // Translate module grid positions to pixel coordinates
                Vector2 srcVec = new Vector2(((srcPos.Item2 + 0.5f) * Sizes.BLOCK_SIZE).Pixels, textr.height - (((4f * srcPos.Item1 + 3.5f) * Sizes.BLOCK_SIZE).Pixels + (float)(srcPos.Item1 * 2 * Sizes.IMAGE_PADDING.Pixels)));
                Vector2 dstVec = new Vector2(((dstPos.Item2 + 0.5f) * Sizes.BLOCK_SIZE).Pixels, textr.height - (((4f * dstPos.Item1 + 0.5f) * Sizes.BLOCK_SIZE).Pixels + (float)(dstPos.Item1 * 2 * Sizes.IMAGE_PADDING.Pixels)));
                // Additional helper positioning calculations
                float min_x = Mathf.Min(srcVec.x, dstVec.x) - Stroke;
                float min_y = Mathf.Min(srcVec.y, dstVec.y) - Stroke;
                float max_x = Mathf.Max(srcVec.x, dstVec.x) + Stroke;
                float max_y = Mathf.Max(srcVec.y, dstVec.y) + Stroke;
                Vector2 diff = srcVec - dstVec;
                float angle = Mathf.Atan2(diff.x, diff.y); // Angle of the connection line in radians
                // Draw testing background rectangle FOR DEBUG PURPOSES ONLY
                //Add(new UiComponent().IgnoreInputPicking().AbsolutePosition((Y - max_y).px(), (X - max_x).px(), min_y.px(), min_x.px()).Size((max_x - min_x).px(), (max_y - min_y).px()).Background(ColorRgba.Black));
                // Draw connection line end dots
                //Add(new UiComponent().Background(ConnectionColorRGBA).IgnoreInputPicking().AbsolutePosition(null, null, srcVec.y.px() - DotSize/2, srcVec.x.px() - DotSize/2).Size(DotSize, DotSize));
                //Add(new UiComponent().Background(ConnectionColorRGBA).IgnoreInputPicking().AbsolutePosition(null, null, dstVec.y.px() - DotSize/2, dstVec.x.px() - DotSize/2).Size(DotSize, DotSize));
                // Draw the connection line itself
                UiComponent line = new UiComponent().Background(ConnectionColorRGBA).IgnoreInputPicking();
                //Px lineTop = (Y - max_y).px(); //(Y - ((max_y + min_y)/ 2f - (Mathf.Cos(angle) * diff.magnitude).Abs())).px();
                //Px lineRight  = (((max_x + min_x)/ 2f) - Stroke).px();
                float a = Mathf.Cos(angle) * diff.magnitude / 2f;
                float b = Mathf.Pow(Mathf.Cos(angle), 2f) * diff.magnitude;
                float l = Mathf.Min(Mathf.Sin(angle).Abs(), Mathf.Cos(angle).Abs()) / Mathf.Sqrt(2f);
                Px lineBottom = (((max_y + min_y)/ 2f) - a.Abs()/*Mathf.Lerp(a, b, l).Abs()*/).px();
                Px lineLeft   = (((max_x + min_x)/ 2f) - Stroke).px();
                line.Size(2*Stroke, diff.magnitude.px()).AbsolutePosition(null, null, lineBottom, lineLeft).AlignSelfCenter();
                ((IComponentWithLayout)line).GetElementForLayout().style.rotate = new UnityEngine.UIElements.StyleRotate(new UnityEngine.UIElements.Rotate(new UnityEngine.UIElements.Angle(angle, UnityEngine.UIElements.AngleUnit.Radian)));
                Add(line);
                /*Add(new Label(new LocStrFormatted("Square Top: " + (Y - max_y))).AbsolutePosition(0, null, null, 0).Background(ColorRgba.Black));
                Add(new Label(new LocStrFormatted("Square Right: " + (X - max_x))).AbsolutePosition(16, null, null, 0).Background(ColorRgba.Black));
                Add(new Label(new LocStrFormatted("Square Bottom: " + min_y)).AbsolutePosition(32, null, null, 0).Background(ColorRgba.Black));
                Add(new Label(new LocStrFormatted("Square Left: " +  min_x)).AbsolutePosition(48, null, null, 0).Background(ColorRgba.Black));
                Add(new Label(new LocStrFormatted("Line Top: " + (Y - max_y))).AbsolutePosition(64, null, null, 0).Background(ColorRgba.Black));
                Add(new Label(new LocStrFormatted("Line Right: " + (((max_x + min_x)/ 2f) - Stroke))).AbsolutePosition(80, null, null, 0).Background(ColorRgba.Black));
                Add(new Label(new LocStrFormatted("Line Bottom: " + min_y)).AbsolutePosition(96, null, null, 0).Background(ColorRgba.Black));
                Add(new Label(new LocStrFormatted("Line Left: " + (((max_x + min_x)/ 2f) - Stroke))).AbsolutePosition(112, null, null, 0).Background(ColorRgba.Black));*/

                // Slightly modified line drawing function from here: https://discussions.unity.com/t/create-line-on-a-texture/41000
                Vector2 t = srcVec;
                float frac = 1f / Mathf.Sqrt(Mathf.Pow(dstVec.x - srcVec.x, 2f) + Mathf.Pow(dstVec.y - srcVec.y, 2f));
                float ctr = 0f;
                while ((int)t.x != (int)dstVec.x || (int)t.y != (int)dstVec.y)
                {
                    t = Vector2.Lerp(srcVec, dstVec, ctr);
                    ctr += frac;
                    // Added for loop to allow drawing thicker "lines" relatively quickly
                    for (int off = -Stroke; off <= Stroke; off++)
                    {
                        if (Mathf.Abs(diff.x) <= Mathf.Abs(diff.y))
                        {
                            textr.SetPixel((int)t.x + off, (int)t.y, ConnectionColor);
                        }
                        else
                        {
                            textr.SetPixel((int)t.x, (int)t.y + off, ConnectionColor);
                        }
                    }
                }
            }

            foreach (Module mod in Entity.Modules)
            {
                foreach (KeyValuePair<string, ModuleConnector> keyValuePair in mod.InputModules)
                {
                    ModuleConnector mc = keyValuePair.Value;

                    //if (moduleId != null && (moduleId != mod.Id || moduleId != mc.ModuleId)) continue;

                    (int y1, int x1) srcPos; // Position of the module that has the output that's connected to the currently handled input
                    if (ModulePlacementCache.TryGetValue(mc.ModuleId, out srcPos))
                    {
                        // Get module that has the output that's connected to the currently handled input
                        Module srcMod = Entity.Modules.Find((Module m) => m.Id == mc.ModuleId);
                        // Add horizontal offset to get the actual output position
                        srcPos.Item2 += (srcMod.Layout.GetWidth(srcMod) - srcMod.Prototype.Outputs.Count) + srcMod.Prototype.Outputs.IndexOf(srcMod.Prototype.Outputs.Find((ModuleConnectorProto mcp) => mcp.Id == mc.OutputId));
                        (int y2, int x2) dstPos = ModulePlacementCache[mod.Id]; // Position of the module that has the currently handled input
                        // Add horizontal offset to get the actual input position
                        dstPos.Item2 += (mod.Layout.GetWidth(mod) - mod.Prototype.Inputs.Count) + mod.Prototype.Inputs.IndexOf(mod.Prototype.Inputs.Find((ModuleConnectorProto mcp) => mcp.Id == keyValuePair.Key));
                        drawConnectionLine(srcPos, dstPos);
                    }
                }
            }
            textr.Apply(); // Push the texture changes to the GPU
        }

        private void AddFreeSlot(Row rowElement, int targetRow, int targetColumn)
        {
            Column column = rowElement.AddAndReturn(new Column())
                .Size(Sizes.BLOCK_SIZE, Sizes.BLOCK_SIZE * 4);

            // add filler
            column.AddAndReturn(new UiComponent())
                  .Size(Sizes.BLOCK_SIZE, Sizes.BLOCK_SIZE);

            AddHelper addHelperUI = new AddHelper(() => this);
            ButtonText button = column.AddAndReturn(new ButtonText(new LocStrFormatted("+")));
            button.Size(Sizes.BLOCK_SIZE, Sizes.BLOCK_SIZE * 2);
            button.Floater(addHelperUI.Display);
            button.OnClick(() =>
            {
                if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
                {
                    if (m_lastCreated != null)
                    {
                        if (TryPlaceAt(m_lastCreated.Prototype, targetRow, targetColumn))
                        {
                            m_lastCreated.Prototype.ExecuteInit(m_lastCreated, log: false);

                            foreach (KeyValuePair<string, int> item in m_lastCreated.NumberData)
                                m_lastCreated.NumberData[item.Key] = item.Value;
                            foreach (KeyValuePair<string, string> item in m_lastCreated.StringData)
                                m_lastCreated.StringData[item.Key] = item.Value;

                            m_lastCreated.Prototype.DisplayUpdate(m_lastCreated);
                            return;
                        }
                    }
                    m_controller.Context.AudioDb.InvalidOp(true).Play();
                }
                else
                {
                    new PickNewModule("Pick module".AsLoc(), NewModules(targetRow, targetColumn), button);
                }
            }, allowKeyPresses: true);
            button.OnRightClick(() =>
            {
                new PickNewModule("Pick template".AsLoc(), NewTemplates(targetRow, targetColumn), button);
            });

            // add filler
            column.AddAndReturn(new UiComponent())
                  .Size(Sizes.BLOCK_SIZE, Sizes.BLOCK_SIZE);
        }

        private IEnumerable<AModuleProtoSelector> NewTemplates(int targetRow, int targetColumn)
        {
            Controller controller = m_controller.Entity;
            StaticEntityProto.ID id = controller.Prototype.Id;

            foreach (KeyValuePair<string, Template> item in TemplateRegistrator.GetTemplates())
                yield return new TemplateModule(controller, this, m_refresh, (m) => m_lastCreated = m, (moduleProto) =>
                {
                    if (TryPlaceAt(moduleProto, targetRow, targetColumn))
                    {
                        return (true, m_lastCreated);
                    }
                    else
                    {
                        return (false, null);
                    }
                }, item);
        }

        private IEnumerable<AModuleProtoSelector> NewModules(int targetRow, int targetColumn)
        {
            Controller controller = m_controller.Entity;
            StaticEntityProto.ID id = controller.Prototype.Id;

            foreach (ModuleProto item in controller.Context.ProtosDb
                                            .All<ModuleProto>()
                                            //.Where(p => p.IsAvailable)
                                            /*.Where(p => p.AllowedDevices.Any(e => e.Equals(id)))*/)
                yield return new NewModule(controller, this, m_refresh, (m) => m_lastCreated = m, (moduleProto) =>
                {
                    if (TryPlaceAt(moduleProto, targetRow, targetColumn))
                    {
                        return (true, m_lastCreated);
                    }
                    else
                    {
                        return (false, null);
                    }
                }, item);
        }

        public bool TryPlaceAt(ModuleProto moduleProto, int targetRow, int targetColumn)
        {
            var module = new Module(moduleProto, Entity.Context, Entity);
            var width = module.Layout.GetWidth(module);
            var placeFound = true;
            var row = Entity.Rows[targetRow];

            var end = targetColumn + width;
            for (int columnEnd = targetColumn; columnEnd < end; columnEnd++)
            {
                if (row[columnEnd].ModuleId != 0)
                {
                    placeFound = false;
                    break;
                }
            }

            if (placeFound)
            {
                for (int i = targetColumn; i < end; i++)
                {
                    row[i] = (module.Id, false);
                }
                row[targetColumn] = (module.Id, true);
                Entity.Modules.Add(module);
                m_lastCreated = module;
                return true;
            }
            else
            {
                m_controller.Context.AudioDb.InvalidOp(true).Play();
                return false;
            }
        }

        private class ModuleIdComparator : ICollectionComparator<long, IEnumerable<long>>
        {
            public bool AreSame(IEnumerable<long> collectionC, Lyst<long> lastKnown)
            {
                if ((lastKnown == null && collectionC != null) || (lastKnown != null && collectionC == null))
                {
                    return false;
                }

                Lyst<long> collection = collectionC?.ToLyst();
                if (lastKnown?.Count != collection?.Count)
                {
                    return false;
                }

                int length = lastKnown.Count;
                for (int i = 0; i < length; i++)
                {
                    if (collection[i] != lastKnown[i])
                    {
                        return false;
                    }
                }

                return true;
            }
        }
    }
}
