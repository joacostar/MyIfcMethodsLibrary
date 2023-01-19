using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Xbim.Ifc;
using Xbim.Ifc4.Interfaces;

namespace MyIfcMethodsLibrary
{
    public class HelperContainers
    {
        #region MethodsToGetContainersIds
        public static string GetElementsData<T>(IfcStore model) where T : IIfcProduct
        {
            string elementsOutput = "";
            var elements = model.Instances.OfType<T>()
                .Select(w => (w.Name, w.GlobalId, w.ExpressType));

            int counter = 1;

            foreach (var (name, globalId, objectType) in elements)
            {
                elementsOutput += $"{counter}\t{name}\t{globalId}\t\t({objectType})\n";
                counter++;
            }
            return elementsOutput;
        }

        /// <summary>
        /// Function returns a string with the Name parameter of the IfcBuildingStorey a given element is contained in. If the element is not contained in any, then returns "None".
        /// </summary>
        /// <param name="element">IfcElement type instance.</param>
        /// <returns>String with storey name or "None".</returns>
        public static string GetStoreyName(IIfcElement element)
        {
            if (element.ContainedInStructure.FirstOrDefault() is IIfcRelContainedInSpatialStructure firstContainer)
            {
                if (firstContainer.RelatingStructure is IIfcBuildingStorey storey)
                    return storey
                        .Name.ToString();
                else if (firstContainer.RelatingStructure is IIfcSpace space)
                    if (space.Decomposes.Any())
                        return space.Decomposes
                            .FirstOrDefault()
                            .RelatingObject
                            .Name.ToString();
                    else
                        return space.Name.ToString();
                else
                    return "No storey nor space";
            }
            else
            {
                return "None";
            }
        }

        /// <summary>
        /// Function returns a list with all the products contained in the given storey, if any.
        /// </summary>
        /// <param name="storey">IfcBuildingStorey instance.</param>
        /// <returns>List of IfcProduct instances.</returns>
        public static List<IIfcProduct> GetStoreyProducts(IIfcBuildingStorey storey)
        {
            if (storey.ContainsElements != null)
            {
                return storey.ContainsElements.FirstOrDefault().RelatedElements.ToList();
            }
            else
            {
                return new List<IIfcProduct>();
            }
        }

        /// <summary>
        /// Function returns a list with all the elements of type <Type> contained in the given storey, if any.
        /// </summary>
        /// <typeparam name="T">Type of elements to return in the list of contained elements.</typeparam>
        /// <param name="storey">IfcBuildingStorey instance.</param>
        /// <returns>List of <T> instances.</returns>
        public static List<T> GetStoreyProducts<T>(IIfcBuildingStorey storey)
        {
            if (storey.ContainsElements != null)
            {
                return storey.ContainsElements.FirstOrDefault().RelatedElements.OfType<T>().ToList();
            }
            else
            {
                return new List<T>();
            }
        }

        public static Dictionary<string, List<IIfcProduct>> GetStoreyNamesProducts(List<IIfcBuildingStorey> storeys)
        {
            var storeyProducts = new Dictionary<string, List<IIfcProduct>>();

            foreach (var storey in storeys)
            {
                storeyProducts.Add(storey.Name.ToString(), storey.ContainsElements.FirstOrDefault()
                    .RelatedElements.ToList());
            }

            return storeyProducts;
        }

        /// <summary>
        /// Function receives a list of IfcProduct instances and returns a dictionary with the products as keys and their respective containing IfcBuildingStorey name parameter as value.
        /// </summary>
        /// <param name="products">Lis of IfcProduct instances.</param>
        /// <returns>Dictionary of <product, respective storey name>.</returns>
        public static Dictionary<IIfcProduct, string> GetProductStorey(List<IIfcProduct> products)
        {
            var productStorey = new Dictionary<IIfcProduct, string>();
            foreach (var product in products)
            {
                productStorey.Add(product, GetStoreyName(product as IIfcElement));
            }
            return productStorey;
        }

        /// <summary>
        /// Borrowed from https://docs.xbim.net/examples/excel-space-report-from-ifc.html
        /// </summary>
        /// <param name="element"></param>
        /// <returns></returns>
        public static IIfcBuildingStorey GetIfcStoreyFromObject(IIfcObject element)
        {
            return element
                .Decomposes
                .Select(r => r.RelatingObject)
                .OfType<IIfcBuildingStorey>()
                .FirstOrDefault();
        }

        public static IIfcBuildingStorey GetIfcStorey(IIfcElement element)
        {
            /// <summary>
            /// TODO: This doesn't work when the element is not contained in any storey, which can happen.
            /// Get the IfcBuildingStorey entity where an IfcElement is contained.
            /// </summary>
            return element
                .ContainedInStructure
                .Select(r => r.RelatingStructure)
                .OfType<IIfcBuildingStorey>()
                .FirstOrDefault();
        }

        public static IIfcBuilding GetIfcBuilding(IIfcElement element)
        {
            /// <summary>
            /// Based on https://docs.xbim.net/examples/excel-space-report-from-ifc.html
            /// </summary>
            var storey = GetIfcStorey(element);
            return storey
                .Decomposes
                .Select(r => r.RelatingObject)
                .OfType<IIfcBuilding>()
                .FirstOrDefault();
        }

        public static IIfcSite GetIfcSite(IIfcElement element)
        {
            var building = GetIfcBuilding(element);
            return building
                .Decomposes
                .Select(r => r.RelatingObject)
                .OfType<IIfcSite>()
                .FirstOrDefault();
        }

        public static IIfcProject GetIfcProject(IIfcElement element)
        {
            var site = GetIfcSite(element);
            return site
                .Decomposes
                .Select(r => r.RelatingObject)
                .OfType<IIfcProject>()
                .FirstOrDefault();
        }

        public static T GetIfcContainingStructure<T>(IIfcSpatialStructureElement element) where T : IIfcSpatialStructureElement
        {
            return element
                .Decomposes
                .Select(r => r.RelatingObject)
                .OfType<T>()
                .FirstOrDefault();
        }
        #endregion
    }
}
