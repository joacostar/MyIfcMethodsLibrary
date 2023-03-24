using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http.Headers;
using System.Text;
using Xbim.Common;
using Xbim.Common.Geometry;
using Xbim.Ifc;
using Xbim.Ifc4.Interfaces;
using static MyIfcMethodsLibrary.ModelGeometryScan;

namespace MyIfcMethodsLibrary
{
    public class ExtrudedElements
    {
        /// <summary>
        /// Function returns a sequence with all the IfcElements with a 3D representation.
        /// If the element is an IfcExtrudedAreaSolid with an IfcRectangularProfileDef, it gives also the length and thickness of the cross-section, and the portions of the length along global X and Y directions.
        /// </summary>
        /// <param name="model">IfcStore instance</param>
        /// <returns>Sequence of (IfcElement, list of numbers)</returns>
        //TODO: This does not consider the orientation that a mapped item can have, possibly giving the wrong orientation.
        //Need to use the cartesian operation that comes with mapped items.
        //TODO: Some wall elements might have an arbitrary polygon defining their cross-section,
        //even though they are essentially rectangular. this happens when walls meeting at non rectangular angles
        //are exported from revit.
        //Need to write a function that finds the largest segment of the polygon and identify it as the length, with its orientation.
        public static IEnumerable<(IIfcElement, List<double>)> Get3DRepresentationPlanBounds(IfcStore model)
        {
            var productsAndSolidModels = ModelGeometryScan.ParametricIfcGeometryInModel(model);
            var elementsAndExtrudedRectangles = productsAndSolidModels
                                                    .Where(IsExtrudedRectangle)
                                                    .Select(GetRectangleBounds);
            var otherSolids = productsAndSolidModels
                                .Where(er => !IsExtrudedRectangle(er));

            IEnumerable<(IIfcElement, List<double>)> elementsAndOtherSolids;
            IEnumerable<(IIfcElement, List<double>)> curtainWallsAndPlates;
            IEnumerable<(IIfcElement, List<double>)> correctedWalls;
            var curtainWalls = model.Instances.OfType<IIfcCurtainWall>();

            //If representation is not an extruded area solid with rectangular profile
            //we use the geometry created for visualization, if it exists
            //TODO: the bounding boxes do not account for global position and rotation of the shape!!
            using (var geom = model.GeometryStore.BeginRead())
            {
                var shapesDict = geom.ShapeInstances
                                        .GroupBy(s => s.IfcProductLabel)
                                        .ToDictionary(group => group.Key, group => group.ToList());

                elementsAndOtherSolids = otherSolids
                                            .Select(er => GetShapeInstanceBounds(er, shapesDict));

                //Curtain walls are treated differently because they are an assembly
                //They are not in the first enumerable because they do not have a 3D representation directly
                //associated to the semantic entity IfcCurtainWall.
                curtainWallsAndPlates = curtainWalls
                                            .Select(cw => GetCurtainWallBounds(cw, shapesDict));
                //NOTE: this is a quick and dirty solution to quickly get the height of
                //walls. I should armonize this later.
                correctedWalls = elementsAndExtrudedRectangles
                                                        .Where(e => IsWall(e.Item1))
                                                        .Select(er => AddLengthZFromShapeInstance(er, shapesDict));
            }
            return elementsAndExtrudedRectangles
                                    .Where(e => !IsWall(e.Item1) && !IsCurtainWall(e.Item1))
                                    .Concat(correctedWalls)
                                    //.Concat(elementsAndOtherSolids)
                                    .Concat(curtainWallsAndPlates);
        }

        static bool IsExtrudedRectangle(ElementRepresentation e)
            => e.RepresentationItem is IIfcExtrudedAreaSolid extrudedAreaSolid
                && extrudedAreaSolid.SweptArea is IIfcRectangleProfileDef;

        static (IIfcElement, List<double>) GetRectangleBounds(ElementRepresentation e)
        {
            double Lx, Ly, thickness, length;
            var extrudedAreaSolid = e.RepresentationItem as IIfcExtrudedAreaSolid;
            var coordinates = HelperCoordinates.GetRectProfileGlobalCoordinates(e.Element, extrudedAreaSolid);
            var coords_1 = coordinates[0];
            var coords_2 = coordinates[1];
            //var coords_3 = coordinates[2];
            var coords_4 = coordinates[3];
            double dx14 = coords_1[0] - coords_4[0];
            double dy14 = coords_1[1] - coords_4[1];
            double dx12 = coords_1[0] - coords_2[0];
            double dy12 = coords_1[1] - coords_2[1];
            double side14 = Math.Sqrt(Math.Pow(dx14, 2) + Math.Pow(dy14, 2));
            double side12 = Math.Sqrt(Math.Pow(dx12, 2) + Math.Pow(dy12, 2));
            length = Math.Max(side14, side12);
            thickness = Math.Min(side14, side12);
            double costheta = side14 > side12
                            ? Math.Abs(dx14) / side14
                            : Math.Abs(dx12) / side12;
            Lx = length * Math.Pow(costheta, 2);
            Ly = length * (1 - Math.Pow(costheta, 2));
            return (e.Element, new List<double> { length, thickness, Lx, Ly });
        }

        static (IIfcElement, List<double>) GetShapeInstanceBounds(ElementRepresentation e, Dictionary<int, List<XbimShapeInstance>> shapesDict)
        {
            double Lx, Ly, Lz, thickness, length;
            var shapes = shapesDict[e.Element.EntityLabel];
                        //.Where(s => s.IfcProductLabel == e.Element.EntityLabel)
                        //.FirstOrDefault();

            if (shapes != null)
            {//CAUTION: These Lx and Ly are not exactly the same as those above. TODO: harmonize this
                var data = new List<double>();
                if (shapes.Count == 1)
                {
                    data = GetEquivalentCentroidAndProjectionsFromSingleShape(shapes[0]);
                }
                else
                {
                    data = GetEquivalentCentroidAndProjectionsFromShapes(shapes);
                }
                
                Lx = data[3];
                Ly = data[4];
                Lz = data[5];
                length = Math.Max(Lx, Ly);
                thickness = Math.Min(Lx, Ly);
                return (e.Element, new List<double> { length, thickness, Lx, Ly, Lz });
            }
            else
            {
                return (e.Element, new List<double> { 0 });
            }
        }

        public static (IIfcElement, List<double>) AddLengthZFromShapeInstance((IIfcElement, List<double>) productsAndSolid, Dictionary<int, List<XbimShapeInstance>> shapesDict)
        {
            var element = productsAndSolid.Item1;
            
            if (!IsWall(element))
            {
                return productsAndSolid;
            }
            else
            {
                var shapes = shapesDict[element.EntityLabel];

                if (shapes != null)
                {//CAUTION: These Lx and Ly are not exactly the same as those above. TODO: harmonize this
                    List<double> data;
                    if (shapesDict.Count == 1)
                    {
                        data = GetEquivalentCentroidAndProjectionsFromSingleShape(shapes.FirstOrDefault());
                    }
                    else
                    {
                        data = GetEquivalentCentroidAndProjectionsFromShapes(shapes);
                    }
                    
                    double Lz = data[5];
                    List<double> dataList = productsAndSolid.Item2;
                    dataList.Add(Lz);
                    return (element, dataList);
                }
                else
                {
                    return productsAndSolid;
                }
            }
        }

        static bool IsWall(IIfcElement element)
        {
            return ((element is IIfcWall) || (element is IIfcWallStandardCase));
        }

        static bool IsCurtainWall(IIfcElement element)
        {
            return (element is IIfcCurtainWall);
        }

        /// <summary>
        /// Return the X, Y, Z coordinates of a curtain wall's center of gravity,
        /// computed from the center of its constituents plate elements, plus the
        /// distance between min and max coordinates along X, Y, and Z axes.
        /// </summary>
        /// <param name="curtainWall"></param>
        /// <returns></returns>
        public static List<double> GetIfcCurtainWallCentroidAndProjections(IIfcCurtainWall curtainWall, Dictionary<int, List<XbimShapeInstance>> shapesDict)
        {
            List<XbimShapeInstance> shapes;

            var plates = curtainWall
                            .IsDecomposedBy
                            .FirstOrDefault()
                            .RelatedObjects
                            .OfType<IIfcPlate>();

            List<XbimShapeInstance> plateShapes = new List<XbimShapeInstance>();

            foreach (var plate in plates)
            {
                shapes = shapesDict[plate.EntityLabel];
                plateShapes.Concat(shapes);
            }

            return GetEquivalentCentroidAndProjectionsFromShapes(plateShapes);
        }

        /// <summary>
        /// Return the World coordinates of the centroid and the cumulative
        /// length along X, Y, and Z of a sequence of shapes, based on their bounding boxes.
        /// </summary>
        /// <param name="shapes">IEnumerable of XbimShapeInstance</param>
        /// <returns>A list of 6 doubles: 3 for the centroid coordinates, plus 3 for the lengths.</returns>
        public static List<double> GetEquivalentCentroidAndProjectionsFromShapes(IEnumerable<XbimShapeInstance> shapes)
        {
            double Xmin = double.PositiveInfinity;
            double Xmax = double.NegativeInfinity;
            double Ymin = double.PositiveInfinity;
            double Ymax = double.NegativeInfinity;
            double Zmin = double.PositiveInfinity;
            double Zmax = double.NegativeInfinity;

            IEnumerable<(XbimPoint3D, XbimPoint3D)> vertices = shapes.Select(GetTransformedCorners);

            foreach (var (a, b) in vertices)
            {
                Xmin = Math.Min(Xmin, Math.Min(a.X, b.X));
                Xmax = Math.Max(Xmax, Math.Max(a.X, b.X));
                Ymin = Math.Min(Ymin, Math.Min(a.Y, b.Y));
                Ymax = Math.Max(Ymax, Math.Max(a.Y, b.Y));
                Zmin = Math.Min(Zmin, Math.Min(a.Z, b.Z));
                Zmax = Math.Max(Zmax, Math.Max(a.Z, b.Z));
            }

            double lengthX = Xmax - Xmin;
            double lengthY = Ymax - Ymin;
            double lengthZ = Zmax - Zmin;
            double Xcg = (Xmin + Xmax) / 2;
            double Ycg = (Ymin + Ymax) / 2;
            double Zcg = (Zmin + Zmax) / 2;

            return new List<double> { Xcg, Ycg, Zcg, lengthX, lengthY, lengthZ };
        }

        /// <summary>
        /// Return the World coordinates of the centroid and the
        /// length along X, Y, and Z of a shape, based on its bounding box.
        /// </summary>
        /// <param name="shape">Instance of XbimShapeInstance</param>
        /// <returns>A list of 6 doubles: 3 for the centroid coordinates, plus 3 for the lengths.</returns>
        public static List<double> GetEquivalentCentroidAndProjectionsFromSingleShape(XbimShapeInstance shape)
        {
            (XbimPoint3D, XbimPoint3D) vertices = GetTransformedCorners(shape);

            XbimPoint3D a = vertices.Item1;
            XbimPoint3D b = vertices.Item2;

            double Xmin = Math.Min(a.X, b.X);
            double Xmax = Math.Max(a.X, b.X);
            double Ymin = Math.Min(a.Y, b.Y);
            double Ymax = Math.Max(a.Y, b.Y);
            double Zmin = Math.Min(a.Z, b.Z);
            double Zmax = Math.Max(a.Z, b.Z);

            double lengthX = Xmax - Xmin;
            double lengthY = Ymax - Ymin;
            double lengthZ = Zmax - Zmin;
            double Xcg = (Xmin + Xmax) / 2;
            double Ycg = (Ymin + Ymax) / 2;
            double Zcg = (Zmin + Zmax) / 2;

            return new List<double> { Xcg, Ycg, Zcg, lengthX, lengthY, lengthZ };
        }

        /// <summary>
        /// Return the min and max vertices of a shape's bounding box in
        /// World coordinates, using the shape's transformation.
        /// </summary>
        /// <param name="shape"></param>
        /// <returns></returns>
        public static (XbimPoint3D, XbimPoint3D) GetTransformedCorners(XbimShapeInstance shape)
        {
            XbimMatrix3D transformation = shape.Transformation;
            XbimPoint3D centroid = shape.BoundingBox.Centroid();
            double Lx = shape.BoundingBox.SizeX;
            double Ly = shape.BoundingBox.SizeY;
            double Lz = shape.BoundingBox.SizeZ;
            double Xmin = centroid.X - Lx / 2;
            double Xmax = centroid.X + Lx / 2;
            double Ymin = centroid.Y - Ly / 2;
            double Ymax = centroid.Y + Ly / 2;
            double Zmin = centroid.Z - Lz / 2;
            double Zmax = centroid.Z + Lz / 2;
            XbimPoint3D minVertex = XbimPoint3D.Multiply(new XbimPoint3D(Xmin, Ymin, Zmin), transformation);
            XbimPoint3D maxVertex = XbimPoint3D.Multiply(new XbimPoint3D(Xmax, Ymax, Zmax), transformation);

            return (minVertex, maxVertex);
        }

        public static (IIfcElement, List<double>) GetCurtainWallBounds(IIfcCurtainWall cw, Dictionary<int, List<XbimShapeInstance>> shapesDict)
        {
            var x = GetIfcCurtainWallCentroidAndProjections(cw, shapesDict);
            double length = Math.Max(x[3], x[4]);
            double thickness = Math.Min(x[3], x[4]);
            double Lx = x[3];
            double Ly = x[4];
            double Lz = x[5];
            double Xcg = x[0];
            double Ycg = x[1];
            return (cw, new List<double> {length, thickness, Lx, Ly, Lz, Xcg, Ycg});
        }

        /// <summary>
        /// Function returns a sequence with all the IfcElements with a 3D representation.
        /// If the element is an IfcExtrudedAreaSolid with an IfcRectangularProfileDef, it gives also the length and thickness of the cross-section, and the portions of the length along global X and Y directions.
        /// </summary>
        /// <param name="model">IfcStore instance</param>
        /// <returns>Sequence of (IfcElement, list of numbers)</returns>        
        public static IEnumerable<(IIfcElement, List<double>)> Get3DRepresentationPlanBoundsGeometric(IfcStore model)
        {
            var productsAndSolidModels = ModelGeometryScan.ParametricIfcGeometryInModel(model);
            //var elementsAndExtrudedRectangles = productsAndSolidModels
            //                                        .Where(IsExtrudedRectangle)
            //                                        .Select(GetRectangleBounds);
            //var otherSolids = productsAndSolidModels
            //                    .Where(er => !IsExtrudedRectangle(er));

            IEnumerable<(IIfcElement, List<double>)> elementsAndSolids;
            IEnumerable<(IIfcElement, List<double>)> curtainWallsAndPlates;
            IEnumerable<(IIfcElement, List<double>)> correctedWalls;
            var curtainWalls = model.Instances.OfType<IIfcCurtainWall>();

            //If representation is not an extruded area solid with rectangular profile
            //we use the geometry created for visualization, if it exists
            //TODO: the bounding boxes do not account for global position and rotation of the shape!!
            using (var geom = model.GeometryStore.BeginRead())
            {
                var shapesDict = geom.ShapeInstances
                                        .GroupBy(s => s.IfcProductLabel)
                                        .ToDictionary(group => group.Key, group => group.ToList());
                //Dictionary<int, List<XbimShapeInstance>> shapesDict = new Dictionary<int, List<XbimShapeInstance>>();
                                        //.ToDictionary(s => s.IfcProductLabel, s => s);
                //foreach (var shape in shapes)
                //{
                //    shapesDict[shape.IfcProductLabel].Add(shape);
                //}

                elementsAndSolids = productsAndSolidModels
                                            //.AsParallel()
                                            .Select(er => GetShapeInstanceBounds(er, shapesDict));

                //Curtain walls are treated differently because they are an assembly
                //They are not in the first enumerable because they do not have a 3D representation directly
                //associated to the semantic entity IfcCurtainWall.
                curtainWallsAndPlates = curtainWalls
                                            //.AsParallel()
                                            .Select(cw => GetCurtainWallBounds(cw, shapesDict));
                //NOTE: this is a quick and dirty solution to quickly get the height of
                //walls. I should armonize this later.
                correctedWalls = elementsAndSolids
                                            //.AsParallel()
                                            .Where(e => IsWall(e.Item1))
                                            .Select(er => AddLengthZFromShapeInstance(er, shapesDict));
            }
            return elementsAndSolids
                                    .Where(e => !IsWall(e.Item1) && !IsCurtainWall(e.Item1))
                                    .Concat(correctedWalls)
                                    //.Concat(elementsAndOtherSolids)
                                    .Concat(curtainWallsAndPlates);
        }

    }
}
