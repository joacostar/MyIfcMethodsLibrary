using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Xbim.Ifc;
using Xbim.Ifc4.Interfaces;

namespace MyIfcMethodsLibrary
{
    public class ModelGeometryScan
    {
        /// <summary>
        /// Function finds al elements of class IfcElement with a geometric representation whose context's target view is "MODEL_VIEW".
        /// For an element with a mapped representation, it looks for any type of IfcExtrudedAreaSolid with a rectangular extruded profile. If none it is found, then it gets just the first mapped representation.
        /// </summary>
        /// <param name="model">Ifc model opened with IfcStore.</param>
        /// <returns>A list with pairs of (element, representation).</returns>
        public static IEnumerable<(IIfcElement,IIfcRepresentationItem)> ModelGeometryScanner(IfcStore model)
        {
            var elementsWithModelViewRepresentation = model.Instances.OfType<IIfcElement>()
                //Get elements that have a geometric representation
                .Where(e => e.Representation != null)
                //From them select those with a representation for the "MODEL_VIEW" target view
                .Where(e =>
                {
                    return e.Representation.Representations
                    .Any(r => (r.ContextOfItems as IIfcGeometricRepresentationSubContext)
                                        .TargetView == IfcGeometricProjectionEnum.MODEL_VIEW);
                })
                //Pair element with first representation in .Items
                .Select(e =>
                {
                    return (e, e.Representation.Representations.Where(r => (r.ContextOfItems as IIfcGeometricRepresentationSubContext).TargetView == IfcGeometricProjectionEnum.MODEL_VIEW)
                    .FirstOrDefault().Items.FirstOrDefault());
                });

            var elementsWithRepresentationItem = elementsWithModelViewRepresentation
                .Where(e => !(e.Item2 is IIfcMappedItem));

            var elementsWithMappedItem = elementsWithModelViewRepresentation
                .Where(e => e.Item2 is IIfcMappedItem)                
                .Select(e =>
                {
                    var mappedItems = (e.Item2 as IIfcMappedItem)
                                        .MappingSource
                                        .MappedRepresentation
                                        .Items;
                    var mappedRectangularItems = mappedItems
                    .Where(i => i is IIfcExtrudedAreaSolid solid 
                    && solid.SweptArea is IIfcRectangleProfileDef);

                    if (mappedRectangularItems.Any())
                        return (e.Item1, mappedRectangularItems.FirstOrDefault());
                    else
                        return (e.Item1, mappedItems.FirstOrDefault());
                });

            return elementsWithRepresentationItem.Concat(elementsWithMappedItem);
        }

        /// <summary>
        /// Function finds al elements of class IfcElement with a geometric representation whose context's target view is "MODEL_VIEW".
        /// </summary>
        /// <param name="model">Ifc model opened with IfcStore.</param>
        /// <returns>A multiline string with the element's Name and Ifc Type, and Ifc Type of the geometric representation.</returns>
        public static string GetElement3DRepresentations(IfcStore model)
        {
            string output = "";
            var elementsWithRepresentationItem = ModelGeometryScanner(model);
            foreach (var (e, r) in elementsWithRepresentationItem)
            {
                output += $"{e.GlobalId},{e.Name},{e.ExpressType},{r.ExpressType}\n";
            }
            return output;
        }
    }
}
