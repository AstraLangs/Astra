using System.Text;
using Astra.Objects.Compiler;
using Astra.Objects.Enums;
using Astra.Objects.Parser.Expression;
using Astra.Objects.Semantic;
using Astra.Objects.Semantic.Symbols;
using Astra.Objects.TypeSystem.SemanticPhase;
using Microsoft.VisualBasic.CompilerServices;

namespace Astra.Objects.TypeSystem;

public class TypeSystem(CompilerOptions options)
{
    private int _intWidth = options.Target.IntWidth;
    
    #region Type Resolution
    
    public TypeBase ResolveSizedType(PrimitiveType primitiveType)
    {
        switch (_intWidth)
        {
            case 32:
                return primitiveType.TypeKind switch
                {
                    PrimitiveTypeKind.Int => new PrimitiveType(PrimitiveTypeKind.Int32),
                    PrimitiveTypeKind.UInt => new PrimitiveType(PrimitiveTypeKind.UInt32),
                    PrimitiveTypeKind.Float => new PrimitiveType(PrimitiveTypeKind.Float32),
                    _ => primitiveType
                };
            case 64:
                return primitiveType.TypeKind switch
                {
                    PrimitiveTypeKind.Int => new PrimitiveType(PrimitiveTypeKind.Int64),
                    PrimitiveTypeKind.UInt => new PrimitiveType(PrimitiveTypeKind.UInt64),
                    PrimitiveTypeKind.Float => new PrimitiveType(PrimitiveTypeKind.Float64),
                    _ => primitiveType
                };
        }
        
        return primitiveType;
    }
    
    #endregion
    
    #region Type Information
    
    public int GetPlatformSpecificWidth(PrimitiveTypeKind type)
    {
        return type switch
        {
            PrimitiveTypeKind.Int or PrimitiveTypeKind.UInt or PrimitiveTypeKind.Float => _intWidth,
            _ => GetWidth(type)
        };
    }

    public static int GetWidth(TypeBase typeBase) => GetWidth(GetPrimitiveKind(typeBase));

    public static int GetWidth(PrimitiveTypeKind type)
    {
        return type switch
        {
            PrimitiveTypeKind.Boolean => 1,
            PrimitiveTypeKind.Int8 or PrimitiveTypeKind.UInt8 or PrimitiveTypeKind.Character  => 8,
            PrimitiveTypeKind.Int16 or PrimitiveTypeKind.UInt16 or PrimitiveTypeKind.Float16 => 16,
            PrimitiveTypeKind.Int32 or PrimitiveTypeKind.UInt32 or PrimitiveTypeKind.Float32 => 32,
            PrimitiveTypeKind.Int64 or PrimitiveTypeKind.UInt64 or PrimitiveTypeKind.Float64 => 64,
            PrimitiveTypeKind.Int128 or PrimitiveTypeKind.UInt128 => 128
        };
    }
    
    public static PrimitiveTypeKind GetTypeByWidth(int width, PrimitiveTypeKind type)
    {
        PrimitiveTypeKind result;
        
        if (width == 1)
            result = PrimitiveTypeKind.Boolean;

        if (IsSignedIntegerType(type))
            result = width switch
            {
                8 => PrimitiveTypeKind.Int8,
                16 => PrimitiveTypeKind.Int16,
                32 => PrimitiveTypeKind.Int32,
                64 => PrimitiveTypeKind.Int64,
                128 => PrimitiveTypeKind.Int128,
            };
        
        if (IsUnsignedIntegerType(type))
            result = width switch
            {
                8 => PrimitiveTypeKind.UInt8,
                16 => PrimitiveTypeKind.UInt16,
                32 => PrimitiveTypeKind.UInt32,
                64 => PrimitiveTypeKind.UInt64,
                128 => PrimitiveTypeKind.UInt128,
            };

        if (IsFloatingType(type))
            result = width switch
            {
                16 => PrimitiveTypeKind.Float16,
                32 => PrimitiveTypeKind.Float32,
                64 => PrimitiveTypeKind.Float64,
                128 => PrimitiveTypeKind.Float128,
            };
        
        throw new InvalidDataException("Invalid primitive type passed into TypeSystem.GetTypeByWidth()");
    }
    
    public static string GetTypeName(TypeBase type)
    {
        switch (type)
        {
            case PrimitiveType primitiveType:
                return primitiveType.TypeKind.ToString().ToLower();
            case NamedType namedType:
                return namedType.Name;
            case EntityType entityType:
                return entityType.Symbol.Name;
            case StructType structType:
                return structType.Symbol.Name;
            case InterfaceType interfaceType:
                return interfaceType.Symbol.Name;
            case EnumType enumType:
                return enumType.Symbol.Name;
            case BitsetType bitsetType:
                return bitsetType.Symbol.Name;
            case ArrayType arrayType:
                return $"Array({GetTypeName(arrayType.BaseType)})";
            case PointerType pointerType:
                return $"Pointer({GetTypeName(pointerType.BaseType)})";
            case ReferenceType referenceType:
                return $"Reference({GetTypeName(referenceType.BaseType)})";
            case NullType:
                return $"Null";
            default:
                return "unknown";
        }
    }

    public static string GetMangledTypeName(TypeBase type)
    {
        List<string> typeName = GetMangledTypeNameInternal(type);

        typeName.Reverse();
        
        return string.Join("", typeName);
    }

    private static List<string> GetMangledTypeNameInternal(TypeBase type)
    {
        List<string> builder = [];
        
        switch (type)
        {
            case PrimitiveType primitiveType:
                builder.Add(primitiveType.TypeKind.ToString().ToLower());
                break;
            case NamedType namedType:
                builder.Add(namedType.Name);
                break;
            case EntityType entityType:
                builder.Add(entityType.Name);
                break;
            case StructType structType:
                builder.Add(structType.Name);
                break;
            case InterfaceType interfaceType:
                builder.Add(interfaceType.Name);
                break;
            case EnumType enumType:
                builder.Add(enumType.Name);
                break;
            case BitsetType bitsetType:
                builder.Add(bitsetType.Name);
                break;
            case ArrayType arrayType:
                builder.Add("Arr");
                builder.AddRange(GetMangledTypeName(arrayType.BaseType));
                break;
            case PointerType pointerType:
                builder.Add("Ptr");
                builder.AddRange(GetMangledTypeName(pointerType.BaseType));
                break;            
            case ReferenceType referenceType:
                builder.Add("Ref");
                builder.AddRange(GetMangledTypeName(referenceType.BaseType));
                break;
            default:
                builder.Add("null");
                break;        
        } 
        
        return builder;
    }
    
    public static PrimitiveTypeKind GetPrimitiveKind(TypeBase type)
    {
        IsPrimitiveKind(type, out PrimitiveTypeKind primitiveType);
        return primitiveType;
    }
    
    public static bool IsPrimitiveKind(TypeBase type, out PrimitiveTypeKind kind)
    {
        if (type is PrimitiveType primitiveType)
        {
            kind = primitiveType.TypeKind;
            return true;
        }
        
        kind = PrimitiveTypeKind.Undefined;
        return false;
    }

    public static bool IsNumericType(TypeBase typeBase)
    {
        PrimitiveTypeKind kind = GetPrimitiveKind(typeBase);
        
        return IsIntegerType(kind) || IsFloatingType(kind);
    }
    
    public static bool IsIntegerType(TypeBase typeBase) => IsIntegerType(GetPrimitiveKind(typeBase));
    public static bool IsIntegerType(PrimitiveTypeKind kind) => IsSignedIntegerType(kind) || IsUnsignedIntegerType(kind);

    public static bool IsSignedIntegerType(TypeBase typeBase) => IsSignedIntegerType(GetPrimitiveKind(typeBase));
    public static bool IsSignedIntegerType(PrimitiveTypeKind kind)
    {
        return kind is PrimitiveTypeKind.Int 
            or PrimitiveTypeKind.Int8 
            or PrimitiveTypeKind.Int16 
            or PrimitiveTypeKind.Int32 
            or PrimitiveTypeKind.Int64 
            or PrimitiveTypeKind.Int128;
    }
    
    public static bool IsUnsignedIntegerType(TypeBase typeBase) => IsUnsignedIntegerType(GetPrimitiveKind(typeBase));
    public static bool IsUnsignedIntegerType(PrimitiveTypeKind kind)
    {
        return kind is 
            PrimitiveTypeKind.UInt or
            PrimitiveTypeKind.UInt8 or
            PrimitiveTypeKind.UInt16 or
            PrimitiveTypeKind.UInt32 or
            PrimitiveTypeKind.UInt64 or
            PrimitiveTypeKind.UInt128;
    }
    
    public static bool IsFloatingType(TypeBase typeBase) => IsFloatingType(GetPrimitiveKind(typeBase));
    public static bool IsFloatingType(PrimitiveTypeKind kind)
    {
        return kind is
            PrimitiveTypeKind.Float or
            PrimitiveTypeKind.Float16 or
            PrimitiveTypeKind.Float32 or
            PrimitiveTypeKind.Float64;
    }
    
    public static bool IsBooleanType(TypeBase type) => IsBooleanType(GetPrimitiveKind(type));
    public static bool IsBooleanType(PrimitiveTypeKind kind) => kind == PrimitiveTypeKind.Boolean;
    
    public static bool IsCharacterType(TypeBase type) => IsCharacterType(GetPrimitiveKind(type));
    public static bool IsCharacterType(PrimitiveTypeKind kind) => kind == PrimitiveTypeKind.Character;
    
    public static bool IsStringType(TypeBase type) => IsStringType(GetPrimitiveKind(type));
    public static bool IsStringType(PrimitiveTypeKind kind) => kind == PrimitiveTypeKind.String;
    
    public static bool IsVoidType(TypeBase type) => IsPrimitiveKind(type, out PrimitiveTypeKind primitiveType) && primitiveType == PrimitiveTypeKind.Void;

    public static bool IsBitsetType(TypeBase typeBase, out BitsetType bitsetType) => (bitsetType = typeBase as BitsetType) is not null;
    public static bool IsBitsetType(TypeBase typeBase) => typeBase is BitsetType;

    public static bool IsEntityType(TypeBase typeBase, out EntityType entityType) => (entityType = typeBase as EntityType) is not null;
    public static bool IsEntityType(TypeBase typeBase) => typeBase is EntityType;
    
    public static bool IsEnumType(TypeBase typeBase, out EnumType enumType) => (enumType = typeBase as EnumType) is not null;
    public static bool IsEnumType(TypeBase typeBase) => typeBase is EnumType;

    public static bool IsInterfaceType(TypeBase typeBase, out InterfaceType interfaceType) => (interfaceType = typeBase as InterfaceType) is not null;
    public static bool IsInterfaceType(TypeBase typeBase) => typeBase is InterfaceType;

    public static bool IsStructType(TypeBase typeBase, out StructType structType) => (structType = typeBase as StructType) is not null;
    public static bool IsStructType(TypeBase typeBase) =>  typeBase is StructType;

    public static bool IsArrayType(TypeBase typeBase, out ArrayType arrayType) => (arrayType = typeBase as ArrayType) is not null;
    public static bool IsArrayType(TypeBase typeBase) => typeBase is ArrayType;
    
    public static bool IsPointerType(TypeBase typeBase, out PointerType arrayType) => (arrayType = typeBase as PointerType) is not null;
    public static bool IsPointerType(TypeBase typeBase) => typeBase is PointerType;
    
    public static bool IsBitwiseCompatible(TypeBase targetType, TypeBase valueType)
    {
        if (IsIntegerType(targetType) && IsIntegerType(valueType))
            return true;

        if (targetType is BitsetType targetBitset && valueType is BitsetType valueBitset)
            return AreTypesCompatible(targetBitset, valueBitset);

        return false;
    }
    
    #endregion
    
    #region Type Promotion

    public TypeBase PromoteTypes(TypeBase leftType, TypeBase rightType)
    {
        if (leftType.Equals(rightType))
            return leftType;

        if (IsNumericType(leftType) && IsNumericType(rightType))
            return PromoteNumericTypes(leftType, rightType);

        if (IsBooleanType(leftType) && IsBooleanType(rightType))
            return leftType;

        if (IsCharacterType(leftType) && IsCharacterType(rightType))
            return leftType;

        if (leftType is PointerType leftPointer && rightType is PointerType rightPointer)
            if (leftPointer.Equals(rightPointer))
                return leftPointer;

        if (leftType is EnumType leftEnum && rightType is EnumType rightEnum)
            if (leftEnum.Symbol == rightEnum.Symbol)
                return leftType;
        
        if (leftType is EnumType && IsIntegerType(rightType))
            return rightType;

        if (rightType is EnumType && IsIntegerType(leftType))
            return leftType;

        if (leftType is BitsetType leftBitset && rightType is BitsetType rightBitset)
            if (leftBitset.Symbol == rightBitset.Symbol)
                return leftType;

        if (leftType is StructType && rightType is StructType)
            throw new InvalidOperationException("Cannot promote different struct types.");

        if (leftType is EntityType && rightType is EntityType)
            throw new InvalidOperationException("Cannot promote different entity types.");

        throw new InvalidOperationException($"Cannot promote types '{leftType}' and '{rightType}'.");
    }

    public TypeBase PromoteNumericTypes(TypeBase leftType,  TypeBase rightType, ExpressionBase expression = null) => new PrimitiveType(PromoteNumericKinds(GetPrimitiveKind(leftType), GetPrimitiveKind(rightType)));

    public PrimitiveTypeKind PromoteNumericKinds(PrimitiveTypeKind leftKind, PrimitiveTypeKind rightKind)
    {
        if (leftKind == rightKind)
            return leftKind;

        if (IsFloatingType(leftKind) && IsFloatingType(rightKind))
            return PromoteFloatingKinds(leftKind, rightKind);
        if (IsFloatingType(leftKind) || IsFloatingType(rightKind))
            return PromoteMixedKinds(leftKind, rightKind);
            
        return PromoteIntegerKinds(leftKind, rightKind);
    }
    
    public PrimitiveTypeKind PromoteIntegerKinds(PrimitiveTypeKind left, PrimitiveTypeKind right)
    {
        if (left == right)
            return left;

        bool leftSigned = IsSignedIntegerType(left);
        bool rightSigned = IsSignedIntegerType(right);

        int leftWidth = GetPlatformSpecificWidth(left);
        int rightWidth = GetPlatformSpecificWidth(right);

        if (leftSigned == rightSigned)
            return leftWidth >= rightWidth ? left : right;

        PrimitiveTypeKind signedType = leftSigned ? left : right;
        PrimitiveTypeKind unsignedType = leftSigned ? right : left;

        int signedWidth = leftSigned ? leftWidth : rightWidth;
        int unsignedWidth = leftSigned ? rightWidth : leftWidth;

        if (signedWidth > unsignedWidth)
            return signedType;

        return GetTypeByWidth(unsignedWidth, PrimitiveTypeKind.Int);
    }
    public PrimitiveTypeKind PromoteFloatingKinds(PrimitiveTypeKind left, PrimitiveTypeKind right) => GetPlatformSpecificWidth(left) >= GetPlatformSpecificWidth(right) ? left : right;

    public PrimitiveTypeKind PromoteMixedKinds(PrimitiveTypeKind left, PrimitiveTypeKind right)
    {
        PrimitiveTypeKind integer = IsFloatingType(left) ? right : left;
        PrimitiveTypeKind floating = IsFloatingType(left) ? left : right;

        int integerBits = GetPlatformSpecificWidth(integer);

        if (IsSignedIntegerType(integer))
            integerBits--;
        
        if (integerBits <= GetWidth(floating))
            return floating;

        return floating switch
        {
            PrimitiveTypeKind.Float16 => PrimitiveTypeKind.Float32,
            PrimitiveTypeKind.Float32 => PrimitiveTypeKind.Float64,
            _ => throw new InvalidOperationException($"Cannot safely promote '{integer}' and '{floating}'.")
        };
    }
    
    #endregion
    
    #region Type Compatibility
    
    public static bool AreTypesCompatible(TypeBase expectedType, TypeBase actualType)
    {
        if (expectedType is PointerType expectedPointer && expectedPointer.BaseType is PrimitiveType { TypeKind: PrimitiveTypeKind.Void })
            return true;
        
        if (IsIntegerType(expectedType) && IsCharacterType(actualType))
            return true;
        
        if (IsPointerType(expectedType) && IsArrayType(actualType))
            return true;
        
        if (IsPointerType(expectedType) && IsIntegerType(actualType))
            return true;
            
        if (expectedType is PrimitiveType expectedPrimitive && actualType is PrimitiveType actualPrimitive &&
            expectedPrimitive.TypeKind == actualPrimitive.TypeKind)
            return true;
        
        if (IsNumericType(expectedType) && IsNumericType(actualType))
            return true;
        
        if (actualType is NullType)
            return expectedType is PointerType or ArrayType or EntityType or InterfaceType;
        
        if (expectedType is PointerType expectedPointer1 && actualType is PointerType actualPointer)
            return AreTypesCompatible(expectedPointer1.BaseType, actualPointer.BaseType);
        
        if (IsEntityType(actualType, out EntityType actualEntity))
            if (IsEntityType(expectedType, out EntityType expectedEntity))
                return IsDerivedFrom(actualEntity.Symbol, expectedEntity.Symbol);
            else if (IsInterfaceType(expectedType, out InterfaceType expectedInterface))
                return ImplementsInterface(actualEntity.Symbol, expectedInterface.Symbol);

        if (IsBitsetType(actualType, out BitsetType actualBitset) && IsBitsetType(expectedType, out BitsetType expectedBitset))
            return actualBitset.Symbol == expectedBitset.Symbol;
        
        if (IsBitsetType(expectedType, out _) && IsIntegerType(actualType))
            return true;
        
        if (IsEnumType(expectedType, out _) && IsIntegerType(actualType))
            return true;
        
        if (IsEnumType(expectedType, out EnumType expectedEnum) && IsEnumType(actualType, out EnumType actualEnum) && expectedEnum.Symbol == actualEnum.Symbol)
            return true;
            
        if (IsStructType(actualType, out StructType actualStruct) && IsStructType(expectedType, out StructType expectedStruct))
            return actualStruct.Symbol == expectedStruct.Symbol;
        
        if (IsStringType(expectedType) && (actualType is PointerType actualPointer1 && IsCharacterType(actualPointer1.BaseType)))
            return true;

        if (expectedType is PointerType expectedPointer2 && IsCharacterType(expectedPointer2.BaseType) && IsStringType(actualType))
            return true;
        
        if (expectedType == actualType)
            return true;
        
        return false;
    }
    
    public static bool IsDerivedFrom(EntitySymbol symbol, EntitySymbol baseEntity)
    {
        if (symbol == baseEntity)
            return true;
        
        EntitySymbol? current = symbol.BaseEntity;

        while (current != null)
        {
            if (current == baseEntity)
                return true;
            current = current.BaseEntity;
        }
        
        return false;
    }
    
    public static bool ImplementsInterface(EntitySymbol entitySymbol, InterfaceSymbol interfaceSymbol)
    {
        if (entitySymbol.Interfaces.Contains(interfaceSymbol))
            return true;

        return entitySymbol.BaseEntity != null && ImplementsInterface(entitySymbol.BaseEntity, interfaceSymbol);
    }
    
    #endregion
}