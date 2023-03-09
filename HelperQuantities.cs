using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Xbim.Ifc;
using Xbim.Ifc4.Interfaces;

namespace MyIfcMethodsLibrary
{
    public class HelperQuantities
    {        
        /// <summary>
        /// Function to print to the console an Ifc product quantities from the ElementQuantity PropertySet.
        /// </summary>
        /// <typeparam name="T">Type of entity derived from IfcProduct.</typeparam>
        /// <param name="model">Instance of an Ifc model.</param>
        /// <param name="elementId">Global Id of the element.</param>
        public static void GetIfcQuantities<T>(IfcStore model, string elementId) where T : IIfcProduct
        {
            var theElement = model.Instances.FirstOrDefault<T>(w => w.GlobalId == elementId);
            var theQuantities = theElement.IsDefinedBy
                .SelectMany(r => r.RelatingPropertyDefinition.PropertySetDefinitions)
                .OfType<IIfcElementQuantity>()
                .SelectMany(qset => qset.Quantities);

            foreach (var q in theQuantities)
            {
                Console.Write($"Name: {q.Name} EXPRESS {q.ExpressType}\t");
                string unit;
                if (((IIfcPhysicalSimpleQuantity)q).Unit is IIfcNamedUnit namedUnit)
                {
                    unit = namedUnit.FullName;
                }
                else
                {
                    // Should get the default unit from the "unit context" if there's such a thing
                    unit = "default";
                }
                if (q is IIfcQuantityVolume volume)
                {
                    Console.WriteLine($"Volume: {volume.VolumeValue} Units {unit}");
                }
                else if (q is IIfcQuantityArea area)
                {
                    Console.WriteLine($"Area: {area.AreaValue} Units {unit}");
                }
                else if (q is IIfcQuantityLength length)
                {
                    Console.WriteLine($"Length: {length.LengthValue} Units {unit}");
                }
            }
        }


        /// <summary>
        /// Function to get a physical quantity of a given Ifc object. It looks for in the IfcElementQuantity Psets associated with the product. NOTE: I could implement a fallback as in the xBIM Toolkit example https://docs.xbim.net/examples/excel-space-report-from-ifc.html.
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="ifcObject"></param>
        /// <param name="quantityName"></param>
        /// <returns></returns>
        public static (double, string) GetIfcQuantityWithName<T>(Dictionary<string, string> defaultUnits, IIfcObject ifcObject, string quantityName) where T : IIfcPhysicalSimpleQuantity
        {
            //TODO: Integrate the output of default unit for both cases
            if (ifcObject is IIfcFlowSegment || ifcObject is IIfcCurtainWall)
            {
                var elementProperty = ifcObject.IsDefinedBy
                    .SelectMany(r => r.RelatingPropertyDefinition.PropertySetDefinitions)
                    .OfType<IIfcPropertySet>()
                    .SelectMany(r => r.HasProperties)
                    .OfType<IIfcPropertySingleValue>()
                    .Where(r => r.Name.ToString().ToUpper().Contains(quantityName.ToUpper()))
                    .FirstOrDefault();

                if (elementProperty != null)
                {
                    double propertyValue = (double)elementProperty.NominalValue.Value;
                    if (elementProperty.Unit is IIfcUnit propertyUnit)
                    {
                        return (propertyValue, propertyUnit.FullName);
                    }
                    else //Unit has been omitted in the definition -> resort to project's default
                    {
                        string defaultUnit = ifcObject is IIfcFlowSegment
                                                ? defaultUnits["LENGTH"]
                                                : defaultUnits["AREA"];
                        return (propertyValue, defaultUnit);
                    }
                }
                else
                {
                    return (-4, $"{quantityName} property of {ifcObject.ExpressType} not found.");
                }
            }
            else
            {
                var elementQuantities = ifcObject.IsDefinedBy
                    .SelectMany(r => r.RelatingPropertyDefinition.PropertySetDefinitions)
                    .OfType<IIfcElementQuantity>()
                    .SelectMany(qset => qset.Quantities);

                string unitName;
                if (elementQuantities.Any())
                {
                    // If IfcElementQuantity is defined for the object, then look for the right type and name.
                    var quantities = elementQuantities
                        .Where(q => q is T && q.Name.ToString().ToUpper().Contains(quantityName.ToUpper()));

                    if (quantities.Any())
                    {
                        // Get the first one (there should be just one).
                        var q = (IIfcPhysicalSimpleQuantity)quantities.FirstOrDefault();

                        // Get units
                        if (q.Unit != null)
                        {
                            switch (q.Unit)
                            {
                                case IIfcContextDependentUnit contextDependentUnit:
                                    unitName = contextDependentUnit.Name;
                                    break;
                                case IIfcConversionBasedUnit conversionBasedUnit:
                                    unitName = $"{conversionBasedUnit.Name} {conversionBasedUnit.ConversionFactor.ValueComponent}";
                                    break;
                                case IIfcSIUnit siUnit:
                                    unitName = $"{siUnit.Name} {siUnit.Prefix.Value}";
                                    break;
                                case IIfcDerivedUnit derivedUnit:
                                    //The UnitType attribute is just the type of unit, like ACCELERATIONUNIT
                                    //This unit entity has subcomponents, like [m] and [s] with exponents.
                                    //I don't expect this kind of unit be used in a quantity set, thus I'm only
                                    //outputting its type for reference.
                                    unitName = $"{derivedUnit.UnitType}";
                                    break;
                                default: //No other relevant types in the schema
                                    unitName = "Unit type not recognized";
                                    break;
                            }
                        }
                        //if (q.Unit is IIfcContextDependentUnit contextDependentUnit)
                        //{
                        //    unitName = contextDependentUnit.Name;
                        //}
                        //else if (q.Unit is IIfcConversionBasedUnit conversionBasedUnit)
                        //{
                        //    unitName = $"{conversionBasedUnit.Name} {conversionBasedUnit.ConversionFactor.ValueComponent}";
                        //}
                        //else if (q.Unit is IIfcSIUnit siUnit)
                        //{
                        //    unitName = $"{siUnit.Name} {siUnit.Prefix.Value}";
                        //}
                        else //Unit has been omitted in the definition -> resort to project's default
                        {
                            switch (quantityName)
                            {
                                case string x when x.ToUpper().Contains("LENGTH"):
                                    unitName = defaultUnits["LENGTH"];
                                    break;
                                case string x when x.ToUpper().Contains("AREA"):
                                    unitName = defaultUnits["AREA"];
                                    break;
                                case string x when x.ToUpper().Contains("VOLUME"):
                                    unitName = defaultUnits["VOLUME"];
                                    break;
                                default:
                                    unitName = $"Project's default {q.ExpressType} unit type";
                                    break;
                            }
                            //if (quantityName.ToUpper().Contains("LENGTH"))
                            //{
                            //    unitName = defaultUnits["LENGTH"];
                            //}
                            //else if (quantityName.ToUpper().Contains("AREA"))
                            //{
                            //    unitName = defaultUnits["AREA"];
                            //}
                            //else if (quantityName.ToUpper().Contains("VOLUME"))
                            //{
                            //    unitName = defaultUnits["VOLUME"];
                            //}
                            //else
                            //{
                            //    unitName = $"Project's {q.ExpressType} unit type";
                            //}
                        }

                        // Get the measurement value.
                        //The following works in C# 8.0 or greater only
                        //return q switch
                        //{
                        //    IIfcQuantityLength length => (length.LengthValue, unitName),
                        //    IIfcQuantityArea area => (area.AreaValue, unitName),
                        //    IIfcQuantityVolume volume => (volume.VolumeValue, unitName),
                        //    _ => (-3, "Quantity not a length, area, or volume.")
                        //};
                        switch(q)
                        {
                            case IIfcQuantityLength length: return (length.LengthValue, unitName);
                            case IIfcQuantityArea area: return (area.AreaValue, unitName);
                            case IIfcQuantityVolume volume: return (volume.VolumeValue, unitName);
                            default: return (-3, "Quantity not a length, area, or volume.");
                        };
                    }
                    else
                    {
                        return (-2, "Quantity of type not found or name not found.");
                    }
                }
                else
                {
                    return (-1, "IfcElementQuantity for element not found");
                }
            }
        }

        //public static (double, string) GetIfcQuantityWithName<T>(IIfcProject project, string id, string quantityName) where T : IIfcPhysicalSimpleQuantity
        //{
        //    var ifcObject = model.Instances.OfType<IIfcObject>().FirstOrDefault(e => e.GlobalId == id);
        //    var quantityWithUnit = GetIfcQuantityWithName<T>(project, ifcObject, quantityName);
        //    double measure = quantityWithUnit.Item1;
        //    string unit = quantityWithUnit.Item2;
        //    return (measure, unit);
        //}


        #region MethodsForUnits
        public static string GetIfcUnitsAssignment(IIfcProject project, IfcUnitEnum unitType)
        {
            // TODO: handle case of IfcDerivedUnit and others
            // Assumes that the units are IfcNamedUnit (most likely the case for length, area, and volume.)

            var unit = project
                .UnitsInContext.Units
                .OfType<IIfcNamedUnit>()
                .Where(u => u.UnitType == unitType)
                .FirstOrDefault();

            //return unit switch
            //{
            //    IIfcSIUnit siUnit => $"{siUnit.Prefix}{siUnit.Name}",
            //    IIfcConversionBasedUnit convUnit => convUnit.Name,
            //    _ => unit.FullName,
            //};
            return unit.FullName;
        }
        #endregion
    }
}
