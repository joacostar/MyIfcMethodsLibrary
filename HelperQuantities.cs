using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Xbim.Ifc;
using Xbim.Ifc4.Interfaces;

namespace MyIfcMethodsLibrary
{
    public enum QuantityType
    {
        Length,
        Area,
        Volume,
        Each
    }
    public static class HelperQuantities
    {        
        /// <summary>
        /// Function to print to the console an Ifc product quantitiesOfReqType from the ElementQuantity PropertySet.
        /// </summary>
        /// <typeparam name="T">Type of entity derived from IfcProduct.</typeparam>
        /// <param name="model">Instance of an Ifc model.</param>
        /// <param name="elementId">Global Id of the element.</param>
        //public static void GetIfcQuantities<T>(IfcStore model, string elementId) where T : IIfcProduct
        //{
        //    var theElement = model.Instances.FirstOrDefault<T>(w => w.GlobalId == elementId);
        //    var theQuantities = theElement.IsDefinedBy
        //        .SelectMany(r => r.RelatingPropertyDefinition.PropertySetDefinitions)
        //        .OfType<IIfcElementQuantity>()
        //        .SelectMany(qset => qset.Quantities);

        //    foreach (var q in theQuantities)
        //    {
        //        Console.Write($"Name: {q.Name} EXPRESS {q.ExpressType}\t");
        //        string unit;
        //        if (((IIfcPhysicalSimpleQuantity)q).Unit is IIfcNamedUnit namedUnit)
        //        {
        //            unit = namedUnit.FullName;
        //        }
        //        else
        //        {
        //            // Should get the default unit from the "unit context" if there's such a thing
        //            unit = "default";
        //        }
        //        if (q is IIfcQuantityVolume volume)
        //        {
        //            Console.WriteLine($"Volume: {volume.VolumeValue} Units {unit}");
        //        }
        //        else if (q is IIfcQuantityArea area)
        //        {
        //            Console.WriteLine($"Area: {area.AreaValue} Units {unit}");
        //        }
        //        else if (q is IIfcQuantityLength length)
        //        {
        //            Console.WriteLine($"Length: {length.LengthValue} Units {unit}");
        //        }
        //    }
        //}


        /// <summary>
        /// Function to get a physical quantity of a given Ifc object. It looks for in the IfcElementQuantity Psets associated with the product. NOTE: I could implement a fallback as in the xBIM Toolkit example https://docs.xbim.net/examples/excel-space-report-from-ifc.html.
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="ifcObject"></param>
        /// <param name="quantityName"></param>
        /// <returns></returns>
        public static (double, string) GetIfcQuantityWithName<T>(
            Dictionary<string, string> defaultUnits,
            IIfcObject ifcObject,
            string quantityName) where T : IIfcPhysicalSimpleQuantity
        {
            //TODO: Integrate the output of default unit for both cases
            if (ifcObject is IIfcFlowSegment || ifcObject is IIfcCurtainWall)
            {
                IIfcPropertySingleValue elementProperty = 
                    ifcObject.IsDefinedBy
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
                    else // Unit has been omitted in the definition -> resort to project's default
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
            else // If not a pipe/duct nor curtain wall
            {
                var elementQuantities = ifcObject.IsDefinedBy
                    .SelectMany(r => r.RelatingPropertyDefinition.PropertySetDefinitions)
                    .OfType<IIfcElementQuantity>()
                    .SelectMany(qset => qset.Quantities);

                string unitName;
                if (elementQuantities.Any())
                {
                    // If IfcElementQuantity is defined for the object, then look for the right type and name.
                    var quantitiesOfReqType = elementQuantities
                        .Where(q => q is T && q.Name.ToString().ToUpper().Contains(quantityName.ToUpper()));

                    if (quantitiesOfReqType.Any())
                    {
                        // Get the first one (there should be just one).
                        var q = (IIfcPhysicalSimpleQuantity)quantitiesOfReqType.FirstOrDefault();

                        // Get units
                        if (q.Unit != null)
                        {
                            unitName = GetIfcUnitName(q.Unit);
                        }
                        else // Unit has been omitted in the definition -> resort to project's default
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
                        }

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
                        if (ifcObject is IIfcPlate || ifcObject is IIfcMember || ifcObject is IIfcOpeningElement)
                        {// These element types might get a classification code from their parent entity
                         // I am doing this only to avoid throwing an error message. These components should have
                         // their classification codes removed if they aggregate another entity.
                            return (1, "EACH");
                        }
                        return (-2, "Quantity of type not found or name not found.");
                    }
                }
                else
                {
                    return (-1, "IfcElementQuantity for element not found");
                }
            }
        }

        public static (double Quantity, string Unit) GetIfcQuantityWithName2<T>(this IIfcObject ifcObject, Dictionary<QuantityType, string> defaultUnits, QuantityType quantityType) where T : IIfcPhysicalSimpleQuantity
        {
            if (ifcObject is IIfcPlate || ifcObject is IIfcMember || ifcObject is IIfcOpeningElement)
            {// These element types might get a classification code from their parent entity
             // I am doing this only to avoid throwing an error message. These components should have
             // their classification codes removed if they aggregate another entity.
                return (1, "EACH");
            }

            var elementQuantities = ifcObject.IsDefinedBy
                .SelectMany(r => r.RelatingPropertyDefinition.PropertySetDefinitions)
                .OfType<IIfcElementQuantity>()
                .SelectMany(qset => qset.Quantities)
                .Where(q => q is T && q.Name.ToString().ToUpper().Contains(quantityType.ToString().ToUpper()));

            string unitName;
            if (elementQuantities.Any())
            {
                // Get the first one (there should be just one).
                var q = (IIfcPhysicalSimpleQuantity)elementQuantities.FirstOrDefault();

                // Get units
                if (q.Unit != null)
                {
                    unitName = GetIfcUnitName(q.Unit);
                }
                else // Unit has been omitted in the definition -> resort to project's default
                {
                    //switch (quantityType)
                    //{
                    //    case string x when x.ToUpper().Contains("LENGTH"):
                    //        unitName = defaultUnits["LENGTH"];
                    //        break;
                    //    case string x when x.ToUpper().Contains("AREA"):
                    //        unitName = defaultUnits["AREA"];
                    //        break;
                    //    case string x when x.ToUpper().Contains("VOLUME"):
                    //        unitName = defaultUnits["VOLUME"];
                    //        break;
                    //    default:
                    //        unitName = $"Project's default {q.ExpressType} unit type";
                    //        break;
                    //}
                    unitName = defaultUnits[quantityType];
                }

                switch (q)
                {
                    case IIfcQuantityLength length: return (length.LengthValue, unitName);
                    case IIfcQuantityArea area: return (area.AreaValue, unitName);
                    case IIfcQuantityVolume volume: return (volume.VolumeValue, unitName);
                    default: return (-3, "Quantity not a length, area, or volume.");
                };
            }
            else // Quantity was not found in BaseQuantities Pset or the Pset did not exist
            {
                return GetIfcQuantityFromSingleProperty(defaultUnits, ifcObject, quantityType);
            }
        }

        public enum QuantityError
        {
            IfcElementQuantityNotFound,
            QuantityOfRequiredTypeNotFound,
            QuantityNotLengthAreaVolume,
            QuantityUnitTypeNotRecognized
        }

        #region MethodsForUnits
        public static string GetIfcUnitsAssignment(this IIfcProject project, IfcUnitEnum unitType)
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

        public static string GetIfcUnitName(IIfcNamedUnit unit)
        {
            switch (unit)
            {
                case IIfcContextDependentUnit contextDependentUnit:
                    return contextDependentUnit.Name;
                case IIfcConversionBasedUnit conversionBasedUnit:
                    return $"{conversionBasedUnit.Name} {conversionBasedUnit.ConversionFactor.ValueComponent}";
                case IIfcSIUnit siUnit:
                    return $"{siUnit.Name} {siUnit.Prefix.Value}";
                case IIfcDerivedUnit derivedUnit:
                    //The UnitType attribute is just the type of unit, like ACCELERATIONUNIT
                    //This unit entity has subcomponents, like [m] and [s] with exponents.
                    //I don't expect this kind of unit be used in a quantity set, thus I'm only
                    //outputting its type for reference.
                    return $"{derivedUnit.UnitType}";
                default: //No other relevant types in the schema
                    return "Unit type not recognized";
            }
        }

        public static (double, string) GetIfcQuantityFromSingleProperty(Dictionary<QuantityType, string> defaultUnits, IIfcObject ifcObject, QuantityType quantityName)
        {
            IEnumerable<IIfcPropertySingleValue> elementPropertySingleValues = ifcObject.IsDefinedBy
                            .SelectMany(r => r.RelatingPropertyDefinition.PropertySetDefinitions)
                            .OfType<IIfcPropertySet>()
                            .SelectMany(r => r.HasProperties)
                            .OfType<IIfcPropertySingleValue>();

            IIfcPropertySingleValue propertyWithFullName = elementPropertySingleValues
                            .Where(r => r.Name.ToString().ToUpper().Contains(quantityName.ToString().ToUpper()))
                            .FirstOrDefault();

            IIfcPropertySingleValue elementProperty;

            if (propertyWithFullName != null)
            {
                elementProperty = propertyWithFullName;
            }
            else
            {
                string simpleQuantityName = SimplifyQuantityName(quantityName.ToString());
                elementProperty = elementPropertySingleValues
                            .Where(r => r.Name.ToString().ToUpper().Contains(simpleQuantityName.ToUpper()))
                            .FirstOrDefault();
            }

            if (elementProperty != null)
            {
                double propertyValue = (double)elementProperty.NominalValue.Value;

                if (elementProperty.Unit is IIfcUnit propertyUnit)
                {
                    return (propertyValue, propertyUnit.FullName);
                }
                else // Unit has been omitted in the definition -> resort to project's default
                {
                    string defaultUnit = defaultUnits[quantityName];
                    //switch (quantityName)
                    //{
                    //    case string x when x.ToUpper().Contains("LENGTH"):
                    //        defaultUnit = defaultUnits["LENGTH"];
                    //        break;
                    //    case string x when x.ToUpper().Contains("AREA"):
                    //        defaultUnit = defaultUnits["AREA"];
                    //        break;
                    //    case string x when x.ToUpper().Contains("VOLUME"):
                    //        defaultUnit = defaultUnits["VOLUME"];
                    //        break;
                    //    default:
                    //        defaultUnit = "Unit type not recognized";
                    //        break;
                    //}

                    return (propertyValue, defaultUnit);
                }
            }
            else
            {
                return (-4, $"{quantityName} property of {ifcObject.ExpressType} not found.");
            }
        }

        public static string SimplifyQuantityName(string quantityFullName)
        {
            switch (quantityFullName)
            {
                case string x when x.ToUpper().Contains("LENGTH"):
                    return "LENGTH";
                case string x when x.ToUpper().Contains("AREA"):
                    return "AREA";
                case string x when x.ToUpper().Contains("VOLUME"):
                    return "VOLUME";
                default:
                    return "Unit type not recognized";
            }
        }
            #endregion
        }
}
