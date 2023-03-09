using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Xbim.Ifc;
//using Xbim.Ifc2x3.RepresentationResource;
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
        public static IEnumerable<ElementRepresentation> ModelGeometryScanner(IfcStore model)
        {
            //NOTE: I should study a more direct of doing this. Right now I'm filtering
            //and then I used the filter again to get the representations. I could try finding
            //elements with 3D representations and 3D representations separately, and then map them.
            //TODO: Add a switch to ignore certain type of elements, like IfcMember or IfcPlate, which
            //tend to be subcomponents. Perhaps add capability to get the higher level container of those parts.
            var elementsWithModelViewRepresentation = model.Instances.OfType<IIfcElement>()
                .Where(e => e.Representation != null)
                .Where(ElementHasModelViewRepresentation)
                .Select(GetElementAndModelViewRepresentation);

            var elementsWithRepresentationItem = elementsWithModelViewRepresentation
                .Where(er => !(er.RepresentationItem is IIfcMappedItem));

            //TODO: encapsulate this with a Func delegate.
            var elementsWithMappedItem = elementsWithModelViewRepresentation
                .Where(e => e.RepresentationItem is IIfcMappedItem)                
                .Select(e =>
                {
                    var mappedItems = (e.RepresentationItem as IIfcMappedItem)
                                        .MappingSource
                                        .MappedRepresentation
                                        .Items;
                    var mappedRectangularItems = mappedItems
                    .Where(i => i is IIfcExtrudedAreaSolid solid 
                    && solid.SweptArea is IIfcRectangleProfileDef);

                    if (mappedRectangularItems.Any())
                        return new ElementRepresentation(e.Element, mappedRectangularItems.FirstOrDefault());
                    else
                        return new ElementRepresentation(e.Element, mappedItems.FirstOrDefault());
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
            var output = new StringBuilder();
            var elementsWithRepresentationItem = ModelGeometryScanner(model);
            foreach (ElementRepresentation er in elementsWithRepresentationItem)
            {
                output.AppendLine($"{er.Element.GlobalId},{er.Element.Name},{er.Element.ExpressType},{er.RepresentationItem.ExpressType}");
            }
            return output.ToString();
        }

        /// <summary>
        /// Return true if the element has a representation in a context with Target View equal to MODEL_VIEW.
        /// </summary>
        public static Func<IIfcElement, bool> ElementHasModelViewRepresentation = e =>
        {
            return e.Representation.Representations.Any(RepresentationIsInModelView);
        };

        /// <summary>
        /// Returns true if the Target View of the representation's context is MODEL_VIEW.
        /// </summary>
        public static Func<IIfcRepresentation, bool> RepresentationIsInModelView = r =>
        {
            return (r.ContextOfItems as IIfcGeometricRepresentationSubContext).TargetView == ModelView;
        };

        /// <summary>
        /// Return an element's first or default representation from MODEL_VIEW view target. The element MUST have one, otherwise an error will occur when attempting to get the first element.
        /// </summary>
        public static Func<IIfcElement, IIfcRepresentationItem> GetElementModelViewRepresentation = e =>
        {
            return e.Representation.Representations
            .Where(RepresentationIsInModelView)
            .FirstOrDefault()
            .Items
            .FirstOrDefault();
        };

        /// <summary>
        /// Return a pair of element and its representation from MODEL_VIEW target view.
        /// </summary>
        public static Func<IIfcElement, ElementRepresentation> GetElementAndModelViewRepresentation = e =>
        {
            return new ElementRepresentation(e, GetElementModelViewRepresentation(e));
        };

        public static IfcGeometricProjectionEnum ModelView = IfcGeometricProjectionEnum.MODEL_VIEW;

        public class ElementRepresentation
        {
            public IIfcElement Element { get; set; }
            public IIfcRepresentationItem RepresentationItem { get; set; }            
            public ElementRepresentation(IIfcElement element, IIfcRepresentationItem item)
            {
                Element = element;
                RepresentationItem = item;
            }
        } 

    }
}
