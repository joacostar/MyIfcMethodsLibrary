using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Xbim.Common;
using Xbim.Ifc;
using Xbim.Ifc4.Interfaces;

namespace MyIfcMethodsLibrary
{
    public class ExtrudedElements
    {
        /// <summary>
        /// Function returns a sequence with all the IfcElements with a 3D representation. If the element is an IfcExtrudedAreaSolid with an IfcRectangularProfileDef, it gives also the length and thickness of the cross-section, and the portions of the length along global X and Y directions.
        /// </summary>
        /// <param name="model">IfcStore instance</param>
        /// <returns>Sequence of (IfcElement, list of numbers)</returns>
        public static IEnumerable<(IIfcElement, List<double>)> GetRectangles(IfcStore model)
        {
            double Lx, Ly, thickness, length;
            var productsAndSolidModels = ModelGeometryScan.ModelGeometryScanner(model)
                .Select(er =>
                {
                    //TODO: use a filter ("Where"). Also, I shouldn't be calling the geometry store at every element of the collection. Separate the treatment and then concatenate the two subcollections.
                    //TODO: have an attribute to know whether the geometry was obtained from parametric IFC entities or from the generated
                    //bounding boxes.
                    if (er.RepresentationItem is IIfcExtrudedAreaSolid extrudedAreaSolid && extrudedAreaSolid.SweptArea is IIfcRectangleProfileDef)
                    {
                        var coordinates = HelperCoordinates.GetRectProfileGlobalCoordinates(er.Element, extrudedAreaSolid);
                        var coords_1 = coordinates[0];
                        var coords_2 = coordinates[1];
                        var coords_3 = coordinates[2];
                        var coords_4 = coordinates[3];
                        double dx14 = coords_1[0] - coords_4[0];
                        double dy14 = coords_1[1] - coords_4[1];
                        double dx12 = coords_1[0] - coords_2[0];
                        double dy12 = coords_1[1] - coords_2[1];
                        double side14 = Math.Sqrt(Math.Pow(dx14, 2) + Math.Pow(dy14, 2));
                        double side12 = Math.Sqrt(Math.Pow(dx12, 2) + Math.Pow(dy12, 2));
                        length = Math.Max(side14, side12);
                        thickness = Math.Min(side14, side12);
                        double costheta = side14 > side12 ? Math.Abs(dx14) / side14 : Math.Abs(dx12) / side12;
                        Lx = length * Math.Pow(costheta, 2);
                        Ly = length * (1 - Math.Pow(costheta, 2));
                        return (er.Element, new List<double> { length, thickness, Lx, Ly });
                    }
                    else
                    {
                        //If representation is not an extruded area solid with rectangular profile
                        //we use the geometry created for visualization, if it exists
                        using (var geom = model.GeometryStore.BeginRead())
                        {
                            var shape = geom.ShapeInstances
                            .Where(s => s.IfcProductLabel == er.Element.EntityLabel)
                            .FirstOrDefault();

                            if (shape != null)
                            {//CAUTION: These Lx and Ly are not exactly the same as those above. TODO: harmonize this                                
                                Lx = shape.BoundingBox.SizeX;
                                Ly = shape.BoundingBox.SizeY;
                                length = -Math.Max(Lx, Ly);
                                thickness = -Math.Min(Lx, Ly);
                                return (er.Element, new List<double> { length, thickness, Lx, Ly });
                            }
                            else
                            {
                                return (er.Element, new List<double> { 0 });
                            }
                        }                        
                    }
                });

            return productsAndSolidModels;
            //TODO: This does not consider the orientation that a mapped item can have, possibly giving the wrong orientation. Need to use the cartesian operation that comes with mapped items.

            //TODO: Some wall elements might have an arbitrary polygon defining their cross-section, even though they are essentially rectangular. this happens when walls meeting at non rectangular angles are exported from revit. Need to write a function that finds the largest segment of the polygon and identify it as the length, with its orientation.
        }

        public static string GetRectanglesInText(IfcStore model) {
            
            var productsAndSolidModels = GetRectangles(model);
            string output = "";

            foreach (var t in productsAndSolidModels)
            {
                string props;
                if (t.Item2[0] == 0)
                {
                    props = "Not an IfcExtrudedAreaSolid";
                }
                else if (t.Item2[0] == -1)
                {
                    props = "IfcExtrudedAreaSolid but not an IfcRectanguleProfileDef";
                }
                else
                {
                    double length = t.Item2[0];
                    double thickness = t.Item2[1];
                    double Lx = t.Item2[2];
                    double Ly = t.Item2[3];
                    props = $"length = {length:0.###}, thickness = {thickness:0.###}, L on X = {Lx:0.###}, L on Y = {Ly:0.###}";
                }

                output += $"{t.Item1.GlobalId},{t.Item1.Name},{t.Item1.ExpressType},{props}\n";
            }
            return output;
        }
    }
}
